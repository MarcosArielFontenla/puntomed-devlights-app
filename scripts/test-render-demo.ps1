#Requires -Version 7.0
param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$tag = 'puntomed-qa21-' + [guid]::NewGuid().ToString('N').Substring(0, 10)
$apiOrigin = 'http://127.0.0.1:5089'
$webOrigin = 'http://127.0.0.1:5189'
$apiImage = 'puntomed-qa21-api'
$webImage = 'puntomed-qa21-web'
$apiContainer = "$tag-api"
$dbContainer = "$tag-db"
$webContainer = "$tag-web"
$started = [System.Collections.Generic.List[string]]::new()

function Run-Docker {
    & docker @args
    if ($LASTEXITCODE -ne 0) { throw 'Falló un comando de Docker del ensayo local.' }
}

function Request($method, $url, $expected, $token, $body, $headers = @{}) {
    if ($token) { $headers.Authorization = "Bearer $token" }
    $arguments = @{ Method = $method; Uri = $url; Headers = $headers; SkipHttpErrorCheck = $true; TimeoutSec = 8 }
    if ($null -ne $body) {
        $arguments.Body = ConvertTo-Json -InputObject $body -Depth 8 -Compress
        $arguments.ContentType = 'application/json'
    }
    $response = Invoke-WebRequest @arguments
    if ($response.StatusCode -ne $expected) { throw "$method ${url}: HTTP $($response.StatusCode), esperado $expected." }
    return $response
}

function Wait-Health($url) {
    foreach ($attempt in 1..30) {
        try {
            $null = Request GET $url 200
            return
        } catch { Start-Sleep -Milliseconds 500 }
    }
    throw "No respondió $url."
}

function Json($method, $path, $status, $token, $body) {
    $response = Request $method ($apiOrigin + $path) $status $token $body
    if ($status -notin 200, 201 -or !$response.Content) { return }
    $content = $response.Content
    if ($content -is [byte[]]) { $content = [Text.Encoding]::UTF8.GetString($content) }
    return ConvertFrom-Json -InputObject $content
}

$settings = @{
    POSTGRES_PASSWORD = [guid]::NewGuid().ToString('N') + ';=fixture'
    ASPNETCORE_ENVIRONMENT = 'Production'
    RENDER = 'true'
    RENDER_SERVICE_ID = 'srv-' + [guid]::NewGuid().ToString('N')
    RENDER_SERVICE_NAME = 'puntomed-api'
    RENDER_SERVICE_TYPE = 'web'
    RENDER_GIT_BRANCH = 'master'
    IS_PULL_REQUEST = 'false'
    PGHOST = 'dpg-puntomed-qa21-a'
    PGPORT = '5432'
    PGDATABASE = 'puntomed_demo_test'
    PGUSER = 'postgres'
    Jwt__Issuer = 'PuntoMed.QA'
    Jwt__Audience = 'PuntoMed.Api.QA'
    Jwt__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    Cors__AllowedOrigins__0 = $webOrigin
    DemoOperations__ProvisionEnabled = 'true'
    DemoProvisioning__Patient__DisplayName = 'Paciente Demo'
}

foreach ($role in 'Patient', 'Professional', 'Admin') {
    $settings["DemoProvisioning__${role}__Email"] = $role.ToLowerInvariant() + '.demo@example.test'
    $settings["DemoProvisioning__${role}__Password"] = [guid]::NewGuid().ToString('N')
}
$settings.PGPASSWORD = $settings.POSTGRES_PASSWORD
$settings.DemoOperations__ServiceId = $settings.RENDER_SERVICE_ID
$settings.DemoOperations__Environment = 'Demo'
$settings.DemoOperations__DatabaseHost = $settings.PGHOST
$settings.DemoOperations__DatabaseName = $settings.PGDATABASE
$previous = @{}
$envArgs = @()
foreach ($name in $settings.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $settings[$name])
    if ($name -ne 'POSTGRES_PASSWORD') { $envArgs += @('-e', $name) }
}

function Demo-Command($operation, $expected = 0, $overrides = @()) {
    & docker run --rm --network $tag @envArgs @overrides $apiImage dotnet /app/PuntoMed.API.dll $operation
    if ($LASTEXITCODE -ne $expected) { throw "$operation terminó con código $LASTEXITCODE. Esperado $expected." }
}

function Start-Api {
    Run-Docker run --rm -d --name $apiContainer --network $tag -p 127.0.0.1:5089:10000 -e PORT=10000 @envArgs $apiImage | Out-Null
    if (!$started.Contains($apiContainer)) { $started.Add($apiContainer) }
    Wait-Health ($apiOrigin + '/health')
}

try {
    if (!$SkipBuild) {
        Run-Docker build -t $apiImage (Join-Path $root 'backend')
        Run-Docker build -t $webImage --build-arg "VITE_API_BASE_URL=$apiOrigin" (Join-Path $root 'frontend')
    }
    Run-Docker network create $tag | Out-Null
    Run-Docker run --rm -d --name $dbContainer --network $tag --network-alias $settings.PGHOST -e POSTGRES_PASSWORD -e "POSTGRES_DB=$($settings.PGDATABASE)" postgres:18-alpine | Out-Null
    $started.Add($dbContainer)
    foreach ($attempt in 1..40) {
        & docker exec $dbContainer pg_isready -h 127.0.0.1 -U postgres -q
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Milliseconds 500
    }
    if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL no quedó disponible.' }

    Demo-Command migrate-demo 1 @('-e', 'RENDER=false')
    Demo-Command migrate-demo 1 @('-e', 'DemoOperations__Environment=Production')
    Demo-Command migrate-demo 1 @('-e', 'RENDER_SERVICE_ID=srv-wrong')
    Demo-Command migrate-demo 1 @('-e', 'RENDER_GIT_BRANCH=feature')
    Demo-Command provision-demo 1 @('-e', 'IS_PULL_REQUEST=true')
    Demo-Command migrate-demo 1 @('-e', 'DemoOperations__DatabaseName=wrong_database')
    Demo-Command migrate-demo 1 @('-e', 'PGHOST=dpg-puntomed-qa21-a.oregon-postgres.render.com', '-e', 'DemoOperations__DatabaseHost=dpg-puntomed-qa21-a.oregon-postgres.render.com')
    Demo-Command provision-demo 1
    Demo-Command migrate-demo
    Run-Docker exec -d -e PGAPPNAME=qa21-operation-lock $dbContainer psql -Xq -U postgres -d $settings.PGDATABASE -c 'SELECT pg_advisory_lock(713620210417); SELECT pg_sleep(90);'
    $held = $false
    try {
        foreach ($attempt in 1..20) {
            $count = Run-Docker exec $dbContainer psql -XAtq -U postgres -d $settings.PGDATABASE -c "SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND granted;"
            if ($count -eq '1') { $held = $true; break }
            Start-Sleep -Milliseconds 300
        }
        if (!$held) { throw 'No se pudo tomar el bloqueo de operaciones para el ensayo.' }
        Demo-Command migrate-demo 1
    } finally {
        Run-Docker exec $dbContainer psql -Xq -U postgres -d $settings.PGDATABASE -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE application_name='qa21-operation-lock';" | Out-Null
    }
    Demo-Command migrate-demo
    Demo-Command provision-demo 1 @('-e', 'DemoProvisioning__Patient__Password=')
    Demo-Command provision-demo 1 @('-e', 'DemoOperations__ProvisionEnabled=false')
    Demo-Command provision-demo

    Start-Api
    Run-Docker run --rm -d --name $webContainer --network $tag -p 127.0.0.1:5189:8099 -e PORT=8099 $webImage | Out-Null
    $started.Add($webContainer)
    Wait-Health ($webOrigin + '/health')
    foreach ($route in '/', '/profesionales/demo', '/reservar', '/profesional/agenda', '/admin') {
        $page = Request GET ($webOrigin + $route) 200
        if ($page.Content -notmatch 'id="root"') { throw 'Falta el HTML de la SPA.' }
    }
    $asset = [regex]::Match($page.Content, 'src="(/assets/[^"]+\.js)"').Groups[1].Value
    $bundle = Request GET ($webOrigin + $asset) 200
    if ("$($bundle.Headers['Cache-Control'])" -notmatch 'immutable' -or !$bundle.Content.Contains($apiOrigin)) { throw 'Bundle o caché incorrectos.' }
    $null = Request GET ($webOrigin + '/assets/no-existe.js') 404
    $null = Request GET ($webOrigin + '/no-existe.svg') 404
    $cors = Request OPTIONS ($apiOrigin + '/api/appointments/me') 204 $null $null @{
        Origin = $webOrigin; 'Access-Control-Request-Method' = 'GET'; 'Access-Control-Request-Headers' = 'authorization'
    }
    if ("$($cors.Headers['Access-Control-Allow-Origin'])" -ne $webOrigin) { throw 'CORS no autorizó la web.' }
    $other = Request GET ($apiOrigin + '/health') 200 $null $null @{ Origin = 'https://otro.example.test' }
    if ($other.Headers.ContainsKey('Access-Control-Allow-Origin')) { throw 'CORS autorizó otro origen.' }

    $tokens = @{}
    foreach ($role in 'Patient', 'Professional', 'Admin') {
        $tokens[$role] = (Json POST '/api/auth/login' 200 $null @{
            email = $settings["DemoProvisioning__${role}__Email"]; password = $settings["DemoProvisioning__${role}__Password"]
        }).accessToken
        $account = Json GET '/api/auth/me' 200 $tokens[$role]
        if ($account.role -ne $role -or ($role -eq 'Patient' -and !$account.patientId)) { throw 'Identidad demo incorrecta.' }
    }
    $profile = Json GET '/api/professionals/me' 200 $tokens.Professional
    if ($profile.name -ne 'Dra. Sofía Demo') { throw 'El perfil demo está mal vinculado.' }
    $publicProfiles = @(Json GET '/api/professionals/search' 200)
    if ($publicProfiles.Count -ne 2) { throw 'Esperaba dos perfiles públicos.' }
    $null = Json GET '/api/admin/professionals' 200 $tokens.Admin
    $null = Json GET '/api/admin/professionals' 403 $tokens.Patient
    $null = Json GET '/api/appointments/me' 401
    $scheduleUrl = '/api/scheduling/me/weekly-schedule'
    $schedule = Json GET $scheduleUrl 200 $tokens.Professional
    if ($schedule.intervals.Count -ne 5) { throw 'Falta el horario inicial.' }
    $availabilityUrl = "/api/professionals/$($profile.id)/availability"
    $slot = (Json GET $availabilityUrl 200).days.slots | Select-Object -First 1
    if (!$slot) { throw 'Falta disponibilidad real.' }
    $booking = Json POST '/api/appointments' 201 $tokens.Patient @{ professionalId=$profile.id; startsAtUtc=$slot.startsAtUtc }

    $changed = Json PUT '/api/professionals/me' 200 $tokens.Professional @{
        contact = 'contacto-editado@example.test'; specialtyId = $profile.specialty.id; establishmentId = $profile.establishment.id
        acceptsPrivateCare = $true; coverageIds = @($profile.coverages.id)
    }
    $null = Json PUT $scheduleUrl 200 $tokens.Professional @{ intervals = @() }
    $pubPath = "/api/admin/professionals/$($profile.id)/publication"
    $null = Json PATCH $pubPath 204 $tokens.Admin @{ isPublished = $false }

    Demo-Command provision-demo 1 @('-e', 'DemoProvisioning__Professional__Email=admin.demo@example.test','-e','DemoProvisioning__Admin__Email=professional.demo@example.test')
    Demo-Command provision-demo 0 @('-e', "DemoProvisioning__Patient__Password=$([guid]::NewGuid().ToString('N'))")
    Run-Docker stop $apiContainer | Out-Null
    Demo-Command migrate-demo
    Start-Api

    $stored = Json GET '/api/professionals/me' 200 $tokens.Professional
    $slots = Json GET $scheduleUrl 200 $tokens.Professional
    $appointments = @(Json GET '/api/appointments/me' 200 $tokens.Patient)
    if ($stored.contact -ne $changed.contact -or $stored.isPublished -or $slots.intervals.Count -ne 0 -or
        $appointments.Count -ne 1 -or $appointments[0].id -ne $booking.id -or $appointments[0].status -ne 'Confirmed') {
        throw 'El aprovisionamiento o el reinicio modificó datos existentes.'
    }
    $null = Json POST '/api/auth/login' 200 $null @{
        email = $settings.DemoProvisioning__Patient__Email; password = $settings.DemoProvisioning__Patient__Password
    }
    $null = Json POST "/api/appointments/me/$($booking.id)/cancel" 204 $tokens.Patient
    Write-Output 'OK: cinco historiales, guardas, dos imágenes, SPA, CORS, tres roles, disponibilidad, reserva y preservación tras reejecución.'
} finally {
    foreach ($container in $started) { & docker stop $container 2>$null | Out-Null }
    & docker network rm $tag 2>$null | Out-Null
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
}
