# PuntoMed — Plataforma de acceso a servicios de salud

> Proyecto académico Full Stack · Bootcamp React + .NET · Diciembre 2026

PuntoMed facilita encontrar profesionales y establecimientos de salud por especialidad y localidad, conocer sus direcciones, contactos y coberturas aceptadas, y reservar turnos cuando hay disponibilidad. Los profesionales gestionan su perfil y agenda, y el administrador mantiene los catálogos de la plataforma. Es un MVP académico con datos ficticios.

La visión, los flujos y las prioridades están en [la documentación del proyecto](PUNTOMED_DOCUMENTACION_PROYECTO.md).

## Equipo

| Integrante | Rol |
|---|---|
| Marcos | Team Lead & Full Stack Developer |
| Valentina | Full Stack Developer |
| Priscila | Full Stack Developer |
| Gianella | Full Stack Developer |

Cada integrante trabaja en funcionalidades completas de frontend y backend, mediante issues y pull requests. Los módulos no son propiedad exclusiva de una persona.

## Demo y estado del MVP

El MVP está integrado en `master` y desplegado en Render. La revisión `f4b3042` pasó CI y el equipo verificó los flujos en Demo el 11/12/2026. El seguimiento de la entrega está en [el issue #21](https://github.com/MarcosArielFontenla/puntomed-devlights-app/issues/21).

- [Abrir PuntoMed Demo](https://puntomed-web.onrender.com)
- [Estado de la API](https://puntomed-api.onrender.com/health) y [catálogo público de centros](https://puntomed-api.onrender.com/api/directory/establishments/search)
- [CI del commit desplegado](https://github.com/MarcosArielFontenla/puntomed-devlights-app/actions/runs/48791800375)

La API Free puede tardar alrededor de un minuto en arrancar tras un período de inactividad. [Render Free](https://render.com/docs/free#spinning-down-on-idle)

### Recorrido de prueba

| Cuenta | Qué probar |
|---|---|
| Visitante | En `/profesionales`, combiná los filtros de localidad, especialidad y cobertura. En `/centros`, probá el filtro de guardia declarada y **Ver mapa**. Al abrir un marcador, verificá su dirección y el enlace a la ficha. Los centros sin coordenadas siguen en el listado. |
| Patient | Elegí un horario desde la ficha de la Dra. Sofía Demo. Registrate o ingresá y confirmá el mismo horario. En **Mis turnos**, cancelá una reserva futura y verificá que el horario vuelva a estar disponible. |
| Professional | Con una cuenta demo vinculada, revisá **Mi perfil**, **Mis horarios** y **Mi agenda**. En una fecha con dos turnos propios confirmados que ya terminaron, marcá uno como **Atendido** y otro como **Ausente**. Volvé a ingresar y verificá los estados en la agenda y en **Mis turnos** de ese paciente. |
| Admin | Con una cuenta aprovisionada, revisá catálogos en `/admin/catalogos` y publicación de perfiles en `/admin/profesionales`. Confirmá el resultado en el directorio público. |

Desde la ficha de un centro, **Ver perfil** abre cada profesional publicado que atiende allí y permite consultar sus horarios.

### Alcance del MVP

- **P0.** Catálogo público de centros y profesionales con búsqueda por especialidad y localidad, perfiles y disponibilidad. Registro de pacientes e inicio de sesión con tres roles. Edición de perfil y horarios, reserva, cancelación, agenda y administración de catálogos y publicación.
- **P1 integrado.** Filtro de profesionales por cobertura, mapa con coordenadas ficticias, filtro de guardia 24 hs declarada, totales diarios de confirmados y cancelados, y estados administrativos Atendido y Ausente. La guardia se muestra como información de demostración.
- **P2 para después del MVP.** Geolocalización, búsqueda por distancia, SignalR, excepciones de horarios y recordatorios por email.

Simplificaciones: una especialidad y un establecimiento principal por profesional; varias coberturas seleccionables y atención particular; localidades y coberturas precargadas; turnos de 30 minutos que se confirman si hay disponibilidad. Se admiten varios establecimientos en el catálogo, sin cuentas independientes por establecimiento ni multitenancy.

Fuera de alcance: IA, diagnósticos, recetas, historias clínicas, integración/validación de afiliaciones de obras sociales o prepagas, facturación, pagos y videoconsultas. Usar únicamente datos ficticios en desarrollo y demostración.

## Stack

| Área | Tecnología |
|---|---|
| Frontend | React, Vite, TypeScript, Tailwind CSS, React Router y Leaflet con mapa base de OpenStreetMap |
| Backend | ASP.NET Core Web API (.NET 10) |
| Arquitectura | Modular Monolith simplificado |
| Persistencia | EF Core y Npgsql con PostgreSQL |
| Base de datos | PostgreSQL 17 en Docker para desarrollo y PostgreSQL 18 en Render Demo |
| Autenticación | ASP.NET Core Identity + JWT |
| Testing | xUnit, Vitest |
| CI | GitHub Actions |
| Hosting | Render Static Site para el frontend y Render Web Service con Docker para la API |
| Gestión de proyecto | GitHub Issues + Projects |

## Arquitectura

```mermaid
flowchart TD
    FE["Frontend React"] --> API["ASP.NET Core API"]
    subgraph MM["Modular Monolith"]
        API --> ID["Identity"]
        API --> DIR["Directory"]
        API --> PR["Professionals"]
        API --> SC["Scheduling"]
        API --> AP["Appointments"]
    end
    ID --> DB[("PostgreSQL")]
    PR --> DB
    SC --> DB
    AP --> DB
    DIR --> DB
```

La API registra cinco módulos. Cada módulo es un proyecto .NET con carpetas Domain, Application e Infrastructure. Los cinco usan una base PostgreSQL compartida, con un schema, un DbContext y un historial de migraciones por módulo.

| Módulo | Responsabilidad |
|---|---|
| Identity | Usuarios, roles, autenticación y pacientes |
| Directory | Establecimientos, localidades, especialidades, coberturas y búsqueda de establecimientos |
| Professionals | Perfiles y búsqueda de profesionales, especialidad, establecimiento y coberturas aceptadas |
| Scheduling | Horarios y disponibilidad |
| Appointments | Reservas, cancelaciones y estados de turnos |

Application puede acceder al DbContext de su módulo. Los controllers exponen HTTP y delegan en servicios de aplicación. Los módulos se integran mediante IDs y contratos públicos. La reserva verifica el horario y serializa las solicitudes concurrentes por profesional con un bloqueo transaccional de PostgreSQL.

No utilizamos CQRS, MediatR, repositorios genéricos, event bus ni microservicios.

## Estructura del repositorio

```text
frontend/               # React SPA
  src/app/              # Composición, routing
  src/components/       # Componentes reutilizables
  src/features/         # Funcionalidades por módulo
  src/lib/              # Cliente HTTP
  src/pages/            # Páginas comunes
backend/
  PuntoMed.sln
  src/API/              # Controllers y Program.cs
  src/Modules/          # Identity, Directory, Professionals, Scheduling, Appointments
  tests/PuntoMed.Tests/
  Dockerfile
docs/DEPLOY_RENDER.md   # Operación y verificación de Render Demo
AGENTS.md               # Convenciones para agentes de código
.github/
  workflows/            # CI
  ISSUE_TEMPLATE/
  pull_request_template.md
```

## Requisitos para levantar el proyecto

- Git.
- SDK .NET 10.0.405 o un parche posterior de la banda 10.0.4xx (ver `backend/global.json`).
- Node.js 22.23.5 y npm. El CI toma la versión de Node de `frontend/.nvmrc`.
- IDE a elección: Visual Studio, Rider o VS Code con soporte C# y TypeScript.
- Docker con Compose v2 para los datos y flujos de desarrollo.

Comprobar herramientas:

```bash
git --version
dotnet --info
node --version
npm --version
```

## Inicio rápido

Con Docker Desktop o el motor Docker en ejecución, .NET 10 y Node.js 22, usá estos comandos desde la raíz del repositorio:

```bash
npm run setup
npm run dev
```

Ejecutá `npm run setup` en el primer clon o después de un `git pull`. El comando prepara PostgreSQL local, instala las dependencias, crea los roles faltantes y configura JWT en User Secrets. Descubre los DbContext registrados en la API y aplica las migraciones que figuran en tu copia del código y están pendientes en cada historial. Así, cuando un módulo incorpora su primer contexto y sus migraciones, el equipo puede usar el mismo comando sin editar el script. Al repetirlo, conserva los datos existentes y la clave JWT válida.

`npm run dev` arranca PostgreSQL si estaba detenido y levanta la API con los datos demo y el frontend en una terminal. Abrí [PuntoMed](http://localhost:5173) o [el health de la API](http://localhost:5080/health). Cerrá los servidores con `Ctrl+C`. Para detener PostgreSQL, ejecutá `docker compose stop postgres`.

En una base local nueva, podés recorrer el catálogo y registrar un paciente. Para probar una reserva completa, [aprovisioná las cuentas locales](#aprovisionamiento-local-de-identity), [vinculá Professional con un perfil demo publicado](#vincular-la-cuenta-professional-a-un-perfil-demo) y creá franjas en **Mis horarios**. El aprovisionamiento de Render prepara esas cuentas y el horario inicial en su propia base.

Para depurar un paso de preparación o ejecutar cada servicio por separado, usá los comandos manuales de abajo.

### 1. Clonar

```bash
git clone https://github.com/MarcosArielFontenla/puntomed-devlights-app.git
cd puntomed-devlights-app
```

Mientras el repositorio sea privado, cada integrante necesita acceso en GitHub para clonarlo.

### 2. Backend (terminal 1)

Configurá primero [los User Secrets de JWT](#inicio-de-sesión-y-jwt). La API HTTP requiere esta configuración, incluso para arrancar y responder a /health sin PostgreSQL.

```bash
cd backend
dotnet restore PuntoMed.sln --locked-mode
dotnet build PuntoMed.sln --no-restore
dotnet run --project src/API/PuntoMed.API.csproj --launch-profile http
```

API de desarrollo: http://localhost:5080

Health: http://localhost:5080/health — debe responder HTTP 200 con {"status":"ok"}. Este endpoint verifica el proceso, no la conexión a la base de datos.

El documento OpenAPI está disponible en Development. [Abrir el JSON local](http://localhost:5080/openapi/v1.json).

### 3. Frontend (terminal 2)

Desde la raíz del repo:

```bash
cd frontend
npm ci
npm run dev
```

Frontend de desarrollo: http://localhost:5173

La configuración local apunta al backend del puerto 5080. Para cambiarla, copiar `frontend/.env.example` a `frontend/.env.local`, ajustar la URL y reiniciar Vite.

```dotenv
VITE_API_BASE_URL=http://localhost:5080
```

Abrí **Profesionales** o **Centros médicos** para comprobar que se cargue el catálogo desde la API. Si estás usando una base nueva, aplicá las migraciones con `npm run setup` antes de iniciar la API. Mantené las dos terminales ejecutándose.

### 4. Validar antes de enviar un PR

Desde la raíz, backend:

```bash
cd backend
dotnet restore PuntoMed.sln --locked-mode
dotnet build PuntoMed.sln -c Release --no-restore
dotnet test PuntoMed.sln -c Release --no-build
```

Desde otra terminal en la raíz, validar el frontend.

```bash
cd frontend
npm ci
npm run lint
npm run test
npm run build
```

`npm run test` ejecuta Vitest una vez. GitHub Actions reproduce estas verificaciones por cada PR y cada push a la rama predeterminada.

Para probar las reservas con PostgreSQL, configurá `PUNTOMED_BOOKING_API_TEST_CONNECTION` con la conexión a una base descartable `puntomed_booking_api_test` en `127.0.0.1`, en un puerto distinto del de desarrollo (55432). Desde `backend/`, ejecutá `dotnet test --filter FullyQualifiedName~BookingApiTests`. La suite aplica migraciones y comprueba la reserva simultánea de dos pacientes, los permisos, la cancelación, la agenda y el registro de asistencia. La conexión es opcional para el resto de la suite.

## PostgreSQL de desarrollo

Para trabajar en datos, cada integrante levanta PostgreSQL 17 en su máquina. El health y sus pruebas siguen funcionando sin base. Con Docker y Docker Compose v2 o posterior en ejecución, usar desde la raíz:

```bash
node backend/scripts/start-dev-db.mjs
docker compose ps postgres
```

El script crea `puntomed_dev` en `127.0.0.1:55432`, espera una consulta SQL exitosa y configura `ConnectionStrings:DefaultConnection` en los user-secrets de la API. Genera una contraseña por máquina en `.puntomed-dev-password.key`, excluida de Git. Conservá ese archivo junto al volumen. Si ya tenías otra conexión, el script la conserva y te avisa. Para elegir la local, respaldá el valor anterior en privado, ejecutá `dotnet user-secrets remove "ConnectionStrings:DefaultConnection" --project backend/src/API/PuntoMed.API.csproj` y repetí el arranque.

Para detener la base, usá `docker compose stop postgres`. Al volver a ejecutar el script se reutilizan los datos y la credencial. Si el puerto está ocupado, liberalo antes de arrancar. Render Demo usa sus propias variables `PG*` para conectarse a PostgreSQL. Las variables `VITE_` son públicas en el navegador.

Con los datos demo habilitados, Directory inicializa los cuatro catálogos juntos solo cuando están vacíos. Si la base ya tiene registros, incluso una carga parcial, conserva los datos. Así un reinicio después de renombrar o desactivar un catálogo mantiene la edición administrativa.

### Administración de catálogos

Con una cuenta Admin, abrí `/admin/catalogos`. Podés crear, editar, desactivar y reactivar especialidades, localidades, coberturas y establecimientos. Al desactivar una localidad también dejan de ofrecerse sus establecimientos en el directorio público. Para probar la API y la integración con reservas, configurá `PUNTOMED_ADMIN_DIRECTORY_TEST_CONNECTION` para una base descartable `puntomed_admin_directory_test` en `127.0.0.1`, con un puerto distinto de 55432. Desde `backend/`, ejecutá `dotnet test --filter FullyQualifiedName~AdminDirectoryApiTests`.

### Migraciones por módulo

Desde `backend/`, restaurá la herramienta local del repositorio y verificá los contextos disponibles:

```bash
dotnet tool restore
dotnet ef --version
dotnet ef dbcontext list --project src/API --startup-project src/API -- --environment Development
```

Al implementar la primera entidad de un módulo, la responsable del issue incorpora el proveedor `Npgsql.EntityFrameworkCore.PostgreSQL` compatible con EF Core 10, registra su contexto en la API y crea la primera migración en el mismo PR. Cada contexto usa `HasDefaultSchema` y configura `MigrationsHistoryTable("__EFMigrationsHistory", schema)` en `UseNpgsql`. Los schemas son `identity`, `directory`, `professionals`, `scheduling` y `appointments`.

Por ejemplo, si modificaste el modelo de Directory, creá la migración desde `backend/` con un nombre que describa el cambio:

```bash
dotnet ef migrations add NombreDelCambio --context DirectoryDbContext --project src/Modules/Directory --startup-project src/API --output-dir Infrastructure/Migrations -- --environment Development
```

Para aplicar manualmente las migraciones existentes de Directory:

```bash
dotnet ef database update --context DirectoryDbContext --project src/Modules/Directory --startup-project src/API -- --environment Development
```

Antes de aplicar, verificá que el entorno apunta a `puntomed_dev`. Una variable `ConnectionStrings__DefaultConnection` de la terminal tiene precedencia sobre user-secrets. Cada integrante aplica las migraciones en su base local. El TL coordina la aplicación explícita en demo después de revisar el PR.

### Alta de profesionales

Desde **Admin → Profesionales → Crear profesional**, ingresá los datos de acceso y un contacto público independiente. Elegí especialidad, centro y modalidades de atención. El alta crea un perfil activo en borrador. La persona puede ingresar a Mi perfil y configurar horarios. Admin puede publicarlo desde el listado. El aprovisionamiento inicial sigue preparando los roles y las cuentas de arranque.

### Aprovisionamiento local de Identity

Desde `backend/`, verificá la conexión local antes de aplicar `InitialIdentity`. Si configuraste `ConnectionStrings__DefaultConnection` en la terminal, ese valor tiene precedencia sobre User Secrets.

```powershell
dotnet tool restore
dotnet ef database update --context IdentityDbContext --project src/Modules/Identity --startup-project src/API -- --environment Development
```

Identity usa el schema `identity` y su historial `identity.__EFMigrationsHistory`. La API no aplica migraciones al arrancar.

Con `InitialIdentity` ya aplicada en `127.0.0.1:55432/puntomed_dev`, ejecutá desde `backend/`:

```powershell
dotnet run --project src/API --launch-profile http -- provision-identity
dotnet run --project src/API --launch-profile http -- provision-identity --demo
```

El primer comando crea los roles faltantes `Patient`, `Professional` y `Admin`. El segundo también crea las cuentas ficticias solicitadas. El comando requiere `Development`, termina tras el aprovisionamiento y devuelve un código distinto de cero si hay un conflicto.

Para `--demo`, abrí **Manage User Secrets** en el proyecto de la API y configurá al menos una de las secciones `IdentityProvisioning:Demo:Professional` o `IdentityProvisioning:Demo:Admin`, con `Email` y `Password` por cuenta. Usá un correo ficticio y una contraseña distinta de 15 a 128 caracteres por cuenta. Los espacios son válidos como parte de una frase. Configurá las contraseñas en User Secrets y mantenelas fuera de argumentos y archivos versionados.

Una cuenta ya existente se conserva si tiene exactamente el rol esperado. Si tiene roles incompatibles, el lote se revierte. Los roles ajenos se informan y, si no interfieren con los nombres administrados ni con las cuentas configuradas, se conservan. El comando no crea perfiles profesionales ni aplica migraciones.

### Vincular la cuenta Professional a un perfil demo

Aplicá las migraciones de Directory, Professionals e Identity. En Professionals debe estar aplicada `AddUniqueIndexOnProfessionalUserId`. Aprovisioná la cuenta con `provision-identity --demo` e iniciá la API con `Directory__SeedDemoData=true` y `Professionals__SeedDemoData=true` para cargar los perfiles. Desde la raíz, en PowerShell, listá los UUID de los perfiles activos:

```powershell
@'
SELECT "Id", "Name" FROM professionals.professionals WHERE "IsActive" ORDER BY "Name";
'@ | docker compose exec -T postgres psql -X -U puntomed_dev -d puntomed_dev
```

Elegí el UUID del perfil de prueba e ingresá el mismo correo ficticio que configuraste en User Secrets para la cuenta Professional:

```powershell
$email = Read-Host 'Correo demo de la cuenta Professional'
$profileId = Read-Host 'UUID del perfil profesional'
Get-Content -Raw backend/scripts/link-demo-professional.sql |
    docker compose exec -T postgres psql -X -U puntomed_dev -d puntomed_dev -v "professional_email=$email" -v "professional_id=$profileId"
```

El script vincula una cuenta activa con el rol Professional a un perfil existente de la base local. Podés repetirlo con la misma cuenta y perfil. Si alguno ya tiene otro vínculo, el comando termina con un error. Al ingresar con la cuenta vinculada, se abre `/mi-perfil`.

### Registro público de pacientes

`POST /api/auth/register` recibe un JSON con `displayName`, `email` y `password`. Requiere `InitialIdentity` aplicada y el rol `Patient` aprovisionado. Devuelve `201` con `userId` y `patientId`. El alta guarda la cuenta, su rol de paciente y el perfil en una sola transacción.

El endpoint admite hasta 8 KiB y cinco solicitudes por minuto por IP, sin cola. El límite de frecuencia es en memoria y opera por instancia. Revisá la identificación de IP y los límites al desplegar detrás de un proxy. Configurá los proxies de confianza en el host antes de usar información reenviada. El endpoint usa la IP de la conexión y no lee directamente `X-Forwarded-For`.

La respuesta `409` informa que el correo ya se registró y puede revelar la existencia de una cuenta. El MVP acepta ese riesgo para comunicar el duplicado. La respuesta no incluye el rol ni otros datos de la cuenta.

El backend valida los nombres, el formato de correo y la política de 15 a 128 caracteres para contraseñas. La comprobación contra listas de contraseñas comunes o comprometidas queda como posible mejora futura, fuera del alcance del MVP y del issue #2.

### Inicio de sesión y JWT

Desde `backend/`, configurá los User Secrets de la API en Development. Los valores de emisor y audiencia del ejemplo son ficticios. Generá una clave distinta para tu entorno con al menos 32 bytes aleatorios y codificala en Base64. Por ejemplo, este bloque genera el valor en memoria sin imprimirlo ni escribir una clave literal en el historial de la terminal.

```powershell
$jwtBytes = New-Object byte[] 32
$jwtRandom = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $jwtRandom.GetBytes($jwtBytes) } finally { $jwtRandom.Dispose() }
$jwtKey = [Convert]::ToBase64String($jwtBytes)
@{ "Jwt:Issuer" = "PuntoMed.Local"; "Jwt:Audience" = "PuntoMed.Api.Local"; "Jwt:SigningKey" = $jwtKey } |
    ConvertTo-Json -Compress |
    dotnet user-secrets set --project src/API/PuntoMed.API.csproj
Remove-Variable jwtKey, jwtBytes, jwtRandom
```

En el host, las variables equivalentes son `Jwt__Issuer`, `Jwt__Audience` y `Jwt__SigningKey`. Usá valores distintos por entorno, con el emisor y la audiencia esperados por esa API. Mantené la clave en el almacén de secretos del host, fuera del repositorio y del frontend. El arranque HTTP falla si falta un valor o la clave no cumple el formato. Los comandos explícitos `provision-identity` y `provision-identity --demo` funcionan sin JWT.

| Endpoint | Solicitud | Respuesta |
| --- | --- | --- |
| `POST /api/auth/login` | JSON con `email` y `password` | `200` con `accessToken`, `tokenType` (`Bearer`) y `expiresAtUtc` |
| `GET /api/auth/me` | Encabezado `Authorization: Bearer <token>` | `200` con `userId`, `role` y `patientId` (nulo para Professional y Admin) |

Login responde `400` ante entradas inválidas, `401` con un mensaje genérico ante credenciales rechazadas, `413` si el cuerpo supera 8 KiB y `429` con `Retry-After` cuando corresponde. `/api/auth/me` admite los tres roles y responde `401` ante una sesión ausente o inválida. Las rutas de agenda, turnos propios y administración aplican políticas por rol. Las pruebas de integración cubren sus permisos.

El token vence tras 15 minutos, con una tolerancia de reloj de hasta 30 segundos. La API verifica el estado y rol actuales en cada solicitud protegida. Un token aún vigente puede volver a ser válido si se reactiva la cuenta o se restaura su rol anterior. En este MVP el token no se renueva y el cierre de sesión del cliente no revoca el token en el servidor.

El inicio de sesión admite diez solicitudes por minuto por IP, con un contador separado del registro. Identity bloquea el acceso por cinco minutos tras cinco fallos consecutivos de contraseña en una cuenta habilitada. Las respuestas genéricas y la verificación con un hash ficticio reducen las señales de enumeración, aunque los tiempos pueden diferir por consultas o escrituras. El límite por IP opera por instancia. Los valores finales de emisor y audiencia, la generación y rotación de claves, los proxies de confianza y un eventual límite distribuido requieren coordinación antes del despliegue.

### Sesión en React

El formulario de `/registro` crea una cuenta de paciente y redirige a `/ingresar`. El inicio de sesión consulta `/api/auth/me` y navega a `/centros` para Patient, `/mi-perfil` para Professional o `/admin` para Admin. Si el paciente arrancó una reserva, el registro y el login conservan la selección y verifican la disponibilidad al volver.

React mantiene la sesión activa en memoria y guarda únicamente el JWT y su vencimiento original en `sessionStorage`. Al recargar la pestaña, incluso con F5 o Ctrl+F5, comprueba el vencimiento y verifica la cuenta y el rol mediante `GET /api/auth/me`. Las pantallas protegidas esperan esa verificación. Si la sesión sigue vigente y el rol tiene acceso, se conserva la ruta actual. Cada recarga usa el mismo vencimiento de 15 minutos desde la emisión. Si falla la conexión, podés reintentar la verificación desde la pantalla protegida.

Al cerrar sesión, vencer el JWT o recibir un `401` de una solicitud autenticada, el cliente limpia la sesión y hay que volver a ingresar. Ante un `403`, la conserva y devuelve el error de permisos a la pantalla que hizo la consulta. Si el navegador bloquea el almacenamiento, el inicio de sesión funciona en memoria y se pierde al recargar. La persistencia está acotada a la sesión de la pestaña y su duración depende del navegador. JavaScript puede leer `sessionStorage`, lo que aumenta la exposición del JWT ante XSS en comparación con guardarlo solo en memoria. La API sigue verificando la identidad y los permisos.

El directorio público funciona sin el token. Ante un `429`, el formulario respeta `Retry-After` cuando el navegador puede leerlo y espera un minuto cuando falta o CORS lo oculta.

## Cómo trabajamos

1. Revisar el Project y tomar el issue asignado por el TL; leer AGENTS.md y la documentación funcional.
2. Leer su alcance y criterios de aceptación. Consultar dudas antes de introducir cambios de arquitectura.
3. Actualizar `master` y crear una rama por issue con el prefijo que corresponda (`feat/`, `fix/`, `chore/`). Identificar en el nombre el número de issue y el cambio.
4. Implementar la funcionalidad completa, escribir las pruebas pertinentes y validar localmente.
5. Abrir un PR hacia `master` y vincular el issue. Usar `Closes #N` cuando el PR cumple sus criterios de aceptación.
6. Revisar el código entre compañeras/os, atender comentarios y esperar CI aprobado.
7. Al hacer merge, verificar que el issue y estado del Project se actualicen.

La rama principal del repositorio es `master`. Ejemplo de trabajo por issue:

```bash
git switch master
git pull --ff-only origin master
git switch -c feat/12-valentina-login
# Implementar y probar los cambios
git add <archivos_modificados>
git commit -m "feat: implement patient login"
git push -u origin feat/12-valentina-login
```

El número y la tarea son ilustrativos. No realizar commits directos sobre la rama principal.

### GitHub Projects

- Vista Backlog: tabla (Title, Assignees, Status, Priority, Sprint, Size, Module, Labels, Linked pull requests).
- Vista Sprint Board: agrupada por Status.
- Estados: Backlog → Ready → In Progress → In Review → Done.
- Label blocked para impedimentos; P0 esencial, P1 diferencial, P2 opcional.

El [Backlog](https://github.com/users/MarcosArielFontenla/projects/9/views/1) reúne todos los issues con sprint, prioridad, tamaño y módulo. El [Sprint Board](https://github.com/users/MarcosArielFontenla/projects/9/views/2) permite seguir el trabajo por estado. Al tomar un issue, asignátelo en GitHub y movelo a In Progress. La persona sugerida en la descripción sirve para orientar el reparto.

### Definition of Done

- [ ] Cumple criterios de aceptación del issue.
- [ ] Frontend y backend integrados, si corresponde.
- [ ] Validaciones, autorización y manejo de errores adecuados.
- [ ] Pruebas pertinentes ejecutadas y CI aprobado.
- [ ] Sin secretos ni datos reales.
- [ ] PR vinculado y revisado; integrado en rama principal.
- [ ] Issue y Project actualizados.

## Cronograma

| Fase | Fechas de 2026 | Objetivo |
|---|---|---|
| Definición | 28–29 nov. | Alcance, arquitectura, repo y organización |
| Sprint 1 | 30 nov.–3 dic. | Foundation, Identity, catálogos iniciales y primer flujo desplegado |
| Sprint 2 | 4–8 dic. | Directorio, búsqueda, perfiles, disponibilidad y reserva |
| Sprint 3 | 9–11 dic. | Cancelaciones, agenda, administración e integración; P1 solo si P0 está estable |
| Estabilización | 12–13 dic. | Pruebas, correcciones, UX y documentación |
| Entrega | 14 dic. | MVP estable |
| Preparación | 15–17 dic. | Ensayo de demo y presentación |
| Presentación | 18 dic. | Demo funcional y arquitectura |

Feature freeze: 11/12. No agregar funcionalidades después; priorizar estabilidad.

## Despliegue en Render

- Render Demo aloja `puntomed-web` como Static Site, `puntomed-api` como Web Service Docker y `puntomed-db` como PostgreSQL privado. El frontend y la API usan HTTPS.
- La [guía de Render Free](docs/DEPLOY_RENDER.md) documenta la configuración, el aprovisionamiento y la actualización manual de API y web. Verificá el commit que queda **Live** en cada servicio.

Para probar el contenedor localmente, creá en la raíz un archivo ignorado por Git llamado `.env.identity-docker.local`. El contenedor necesita `Jwt__Issuer`, `Jwt__Audience` y `Jwt__SigningKey` incluso para responder a `/health`. Usá un archivo local con acceso restringido y una clave descartable de al menos 32 bytes aleatorios codificados en Base64. Los valores de emisor y audiencia del ejemplo son ficticios. Este bloque de PowerShell crea el archivo sin mostrar la clave ni escribirla literalmente en el historial. Si ya existe, revisá su configuración en privado.

```powershell
$jwtEnvFile = '.env.identity-docker.local'
if (-not (Test-Path -LiteralPath $jwtEnvFile)) {
    $jwtBytes = New-Object byte[] 32
    $jwtRandom = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $jwtRandom.GetBytes($jwtBytes) } finally { $jwtRandom.Dispose() }
    @(
        'Jwt__Issuer=PuntoMed.Docker.Local'
        'Jwt__Audience=PuntoMed.Api.Docker.Local'
        ('Jwt__SigningKey=' + [Convert]::ToBase64String($jwtBytes))
    ) | Set-Content -LiteralPath $jwtEnvFile -Encoding Ascii
    Remove-Variable jwtBytes, jwtRandom
}
docker build -t puntomed-api:local backend
docker run --rm --env-file .env.identity-docker.local -p 127.0.0.1:8080:8080 puntomed-api:local
```

Abrí [el health del contenedor](http://localhost:8080/health). Con las claves JWT válidas y la carga de datos demo de Directory desactivada, la prueba de health funciona sin conexión a PostgreSQL.

La publicación y la configuración de los entornos quedan a cargo del TL.

---

Proyecto académico. El producto y su diseño visual seguirán evolucionando con el equipo.
