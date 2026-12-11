# Prompt para Codex — PuntoMed | Foundation / Sprint 1

> Revisión 2 · 29/11/2026 · Plataforma de acceso a servicios de salud

> Este documento conserva las instrucciones de Foundation para Sprint 1. Para instalar, probar y desplegar el MVP actual, consultá el [README](README.md) y la [guía de Render](docs/DEPLOY_RENDER.md).

Actuá como Senior Full Stack Engineer. Trabajá sobre el repositorio local que abrió Marcos (TL). El objetivo de esta sesión es generar una base compilable, ejecutable, testeable y fácil de clonar para un equipo de bootcamp. No implementar el producto completo.

## 1. Contexto y restricciones del producto

- Nombre provisional: **PuntoMed**. Si el repositorio ya tiene un nombre de producto confirmado, utilizar ese nombre y un identificador .NET válido de forma consistente en toda la solución, rutas y documentación.
- Equipo confirmado: Marcos (TL y Full Stack), Valentina, Priscila y Gianella (Full Stack).
- MVP académico de una plataforma pública de búsqueda de profesionales y establecimientos de salud, por especialidad y localidad, con información de dirección, contacto, coberturas aceptadas y turnos como funcionalidad complementaria. Varios establecimientos dentro de la misma plataforma; sin multitenancy ni administración autónoma por establecimiento.
- Roles: Patient (paciente), Professional (profesional), Admin (administrador de plataforma). El catálogo de perfiles publicados puede consultarse sin iniciar sesión; reservar requiere autenticación.
- Entrega: 14/12/2026. Presentación: 18/12/2026. Feature freeze: 11/12/2026.
- El TL prepara la foundation; cada integrante implementará funcionalidades completas (frontend + backend) en issues posteriores.
- No implementar autenticación completa, CRUDs, catálogo, búsqueda, perfiles, mapas, coberturas, agenda, turnos, dashboard, diseños finales ni datos reales en este scaffold.
- No integrar IA, Semantic Kernel, chatbots, pagos, historia clínica, recetas, diagnósticos ni multitenancy.
- Guardia 24 hs: información declarativa opcional (P1) del establecimiento, con datos ficticios; no es disponibilidad en tiempo real ni un servicio de urgencias. No implementar solicitudes de guardia, filas de espera, triage ni atención clínica. SignalR queda P2 y no se incorpora ahora. No crear el antiguo módulo WalkInCare.

## 2. Inspección inicial

1. Revisar archivos existentes, instrucciones AGENTS.md, estado de Git, rama por defecto y herramientas instaladas.
2. Leer README.md y, si está presente, PUNTOMED_DOCUMENTACION_PROYECTO.md (guía funcional del equipo) entregados junto a este prompt. Si existe BE_MODULAR_MONOLITH_BOOTCAMP_TEMPLATE.md, usarlo como referencia arquitectónica; para esta etapa prevalece el alcance más acotado del presente prompt. No aplicar el template original de tres proyectos por módulo.
3. Conservar el trabajo preexistente. Si el repositorio está vacío, generarlo en la raíz actual; no crear un repositorio anidado.
4. Preferir .NET 10 (net10.0) acordado para el equipo; comprobar SDK y herramientas antes de generar. Usar Node.js 22 LTS con versión compatible con el Vite seleccionado, npm y TypeScript. Si una herramienta falta, documentar el bloqueo y avanzar con las partes independientes; no cambiar de stack silenciosamente.
5. Elegir versiones estables y compatibles de paquetes; fijar versiones y lockfile. No añadir dependencias especulativas.

## 3. Stack y decisiones arquitectónicas

| Área | Decisión |
|---|---|
| Frontend | React + Vite + TypeScript + Tailwind CSS + React Router |
| Backend | ASP.NET Core Web API con controllers |
| Arquitectura | Modular Monolith simplificado |
| Persistencia | EF Core + Npgsql / PostgreSQL |
| DB prevista | Neon; portable a Supabase/Railway |
| Autenticación prevista | ASP.NET Core Identity + JWT Bearer (feature posterior) |
| Testing | xUnit + Vitest |
| CI | GitHub Actions |
| Hosting previsto | Vercel (frontend), Railway (API) |

Un monolito con un único proceso API y una única base PostgreSQL. Un proyecto .csproj por módulo y carpetas internas Domain, Application e Infrastructure; una sola class library para cada módulo. No CQRS, MediatR, repositorios genéricos, Unit of Work propio, event bus, microservicios, Shared abstractions ni Clean Architecture estricta dentro de cada módulo.

- Controllers: HTTP, validaciones de transporte, mapeo de resultados; no acceso directo a DB ni reglas de negocio.
- Domain: entidades y reglas puras; evitar dependencias de framework.
- Application: servicios concretos y DTOs; pueden usar el DbContext propio del módulo directamente.
- Infrastructure: EF Core, migraciones, integraciones.
- API referencia todos los módulos para exponer endpoints y composición. Los módulos no referencian API; sin referencias entre módulos inicialmente. Futuras integraciones mediante servicios y DTOs explícitos, referencias unidireccionales documentadas y sin ciclos. No compartir DbContexts ni entidades entre módulos.
- No diseñar abstracciones por anticipado. Los módulos vacíos son fronteras previstas, no features implementadas.

## 4. Estructura objetivo

```text
/
  README.md
  AGENTS.md
  .gitignore
  .editorconfig
  .github/
    workflows/ci.yml
    ISSUE_TEMPLATE/feature.md
    ISSUE_TEMPLATE/bug.md
    pull_request_template.md
  frontend/
    package.json
    package-lock.json
    .env.example
    .nvmrc
    src/
      app/
      components/
      features/
        identity/
        directory/
        professionals/
        scheduling/
        appointments/
      lib/
        api.ts
      pages/
      styles/
    vite.config.ts
  backend/
    PuntoMed.sln
    global.json
    src/
      API/
        PuntoMed.API.csproj
        Program.cs
        appsettings.json
        appsettings.Development.json
        Properties/launchSettings.json
        Controllers/
      Modules/
        Identity/
          PuntoMed.Modules.Identity.csproj
          ModuleRegistration.cs
          Domain/
          Application/
          Infrastructure/
        Directory/
        Professionals/
        Scheduling/
        Appointments/
    tests/
      PuntoMed.Tests/
    Dockerfile
```

Los cuatro módulos restantes repiten la estructura de Identity. No crear carpetas vacías que desaparezcan al clonar: usar un .gitkeep cuando sea necesario; colocar código real únicamente donde exista una responsabilidad en esta foundation. Si cambió el nombre PuntoMed, adaptar las rutas de toda la documentación.

## 5. Backend foundation

- Crear solución .sln tradicional (formato explícito cuando el SDK lo permita) y los seis proyectos de producción: API + cinco class libraries. Agregar a la solución un proyecto xUnit (siete proyectos en total).
- Configurar referencias API -> módulos. Cada módulo expone su método de registro, por ejemplo AddIdentityModule, AddDirectoryModule, AddProfessionalsModule, AddSchedulingModule y AddAppointmentsModule. La composición en Program.cs debe ser explícita. No confundir AddIdentityModule con AddIdentity de ASP.NET Core.
- Preparar paquetes EF Core/Npgsql compatibles para módulos cuando corresponda. No crear DbContexts vacíos ni migraciones sin entidades; la primera feature de cada módulo incorporará su contexto, mappings y migraciones. No instalar dotnet-ef global; preferir tool manifest del backend con versión compatible si se incorpora.
- Configurar ASP.NET Core Controllers, OpenAPI en Development y respuesta estándar de errores mediante ProblemDetails. Eliminar WeatherForecast u otros ejemplos del template.
- Endpoint público de liveness GET /health con HTTP 200 y JSON estable {"status":"ok"}; solo confirma que el proceso está vivo, no que PostgreSQL esté conectado.
- Fijar perfil HTTP de desarrollo en http://localhost:5080 y usar configuración explícita para deployment. Permitir origen local http://localhost:5173 por CORS; permitir orígenes de producción configurables. No permitir origen comodín con credenciales.
- El proceso debe iniciar sin DB y sin JWT key en esta etapa; futuras features que requieran DB/firmas deberán validar su configuración. No simular autenticación exitosa, ni exponer información privada, ni rutas falsamente protegidas.
- No guardar secretos en el repositorio. Usar ConnectionStrings:DefaultConnection y Jwt:SigningKey como convenciones futuras; secretos de desarrollo mediante user-secrets y de producción mediante variables del host. No crear cuentas ni credenciales de ejemplo reales.

## 6. Fronteras de módulos para el backlog (no implementar ahora)

| Módulo | Schema | Entidades previstas | Responsabilidad |
|---|---|---|---|
| Identity | identity | User (ASP.NET Core Identity), Patient | Registro, login, roles Patient/Professional/Admin, perfil paciente |
| Directory | directory | Specialty, Location, Establishment, Coverage | Catálogos, establecimientos y búsqueda de establecimientos |
| Professionals | professionals | Professional, ProfessionalCoverage | Perfiles, búsqueda de profesionales, especialidad, establecimiento principal y coberturas aceptadas |
| Scheduling | scheduling | WorkingSchedule, ScheduleException (opcional) | Horarios y disponibilidad |
| Appointments | appointments | Appointment | Reserva, cancelación y agenda |

Las entidades son conceptuales; no generar clases vacías ni tablas todavía. Cuando se implemente persistencia: un DbContext por módulo, default schema propio, tabla de historial de migraciones independiente en el schema del módulo; misma conexión PostgreSQL, IDs escalares entre módulos, no navegaciones EF cruzadas. Coordinar migraciones por issue; no hacer Database.Migrate automáticamente al iniciar. Usar desarrollo/test separados de producción; no tocar ninguna DB remota en esta sesión.

Reglas para futuros issues (no implementar en Foundation): un establecimiento principal y una especialidad por profesional, coberturas y localidades precargadas, relación profesional-cobertura múltiple, atención particular indicada explícitamente, catálogo público de perfiles activos/publicados. Directory es dueño de catálogos y búsqueda de establecimientos; Professionals es dueño de la búsqueda de profesionales y puede consultar contratos públicos de Directory en una sola dirección para filtrar y enriquecer resultados. Directory nunca referencia Professionals; no hacer joins SQL entre schemas ni acceso a DbContexts ajenos. El profesional solo edita su perfil y horarios; el administrador gestiona catálogos y publicación. Turnos de 30 minutos inicialmente, fechas en UTC persistidas y presentación en America/Argentina/Buenos_Aires; impedir superposiciones incluso bajo concurrencia (restricción/estrategia transaccional), liberar slots al cancelar, validar disponibilidad y autorización en backend. Confirmed y Cancelled son esenciales; Completed y NoShow son P1. El filtro por cobertura, mapa y señalización de guardia declarada son P1; el mapa se basará en coordenadas ficticias, y no se precisa geolocalización. No consultar ni verificar afiliaciones a obras sociales.

## 7. Frontend foundation

- Vite + React + TypeScript, Tailwind según la versión instalada, React Router. Usar npm y lockfile. Fijar versión Node compatible en .nvmrc/CI.
- Estructura por features, pequeño layout responsivo, una página Home con nombre provisional y estado de conexión a la API; una página Not Found. No hacer UI final, pantallas completas, mocks de negocio ni componentes innecesarios.
- API client liviano sobre fetch, configurable mediante VITE_API_BASE_URL. Defaults de desarrollo coherentes con puerto 5080, .env.example sin secretos, manejo básico de HTTP no exitosos y error de red.
- Home debe mostrar estado real del GET /health (loading, conectado o no disponible). No mostrar elementos médicos reales.
- No incorporar store global, Axios, librerías de formularios, UI kits, SignalR ni SDK IA por anticipado.
- Configurar ESLint, Vitest y un test significativo del estado de API con fetch mockeado; que ejecuciones CI no abran modo watch. Mantener puerto 5173 estable.

## 8. Testing, CI y despliegue

- xUnit: al menos una prueba de integración del GET /health con WebApplicationFactory y referencia al API (exponer Program para el host de prueba si corresponde); sin dependencia de PostgreSQL real. Verificar código 200 y cuerpo JSON.
- Vitest: probar render/resultado de health client o componente, incluyendo error. No test ficticio que siempre pase.
- GitHub Actions: jobs backend (restore, build, test) y frontend (npm ci, lint, test no-watch, build) en PRs y rama principal real; comprobar rutas y versiones de actions. No exigir secretos ni DB para el CI del scaffold.
- Gitignore: bin/obj, IDE, node_modules, dist, coverage, TestResults, .env locales, credenciales y logs; mantener .env.example y appsettings no sensibles.
- Preparar Dockerfile multi-stage de backend para Railway, con contexto backend/, restore respetando todos los project references, publicación Release y puerto runtime/configuración compatible con el host. Revisar el Dockerfile y documentar comandos reales. No instalar Docker solamente para validar; si está disponible, ejecutar build y smoke test. No desplegar, comprar servicios ni crear recursos externos.
- Preparar la configuración mínima necesaria para SPA en Vercel si aplica (fallback para rutas de React Router; no interceptar assets). Documentar frontend/ como root.
- No configurar deploy automático a producción ni migraciones automáticas durante Foundation.

## 9. Colaboración y documentación

- Crear AGENTS.md breve en la raíz: leer README, guía del proyecto si está presente y el issue asignado; respetar alcance, módulos, criterios, rama y convenciones; implementar solo lo asignado, probar y reportar evidencias; no introducir abstracciones, refactors ajenos, secretos o datos reales. Si existe, conservarlo y ajustar únicamente lo necesario a la nueva visión.
- Crear templates GitHub para feature (user story, valor, alcance, exclusiones, criterios de aceptación, dependencias, tareas backend/frontend, testing) y bug (pasos, resultado esperado/actual).
- PR template: issue relacionado con Closes #N, resumen, cómo probar, screenshots si aplica, checklist de CI, pruebas y secretos.
- Trabajar sobre rama principal del repo como base; si la base ya existe, no renombrarla. No crear ramas de las integrantes, Issues, Project ni PR remotos desde este prompt. Marcos se encargará de configurar GitHub Projects y asignar los issues.
- Mantener y actualizar el README entregado, verificando que todos los comandos y rutas coincidan con el scaffold real. Distinguir estado implementado de roadmap. Incluir requisitos, clonado, comandos de arranque/test, URLs, futura configuración DB local, convenciones y workflow de contribución.
- No hacer commit/push ni modificar configuración remota sin una instrucción explícita posterior. Entregar cambios locales revisables.

## 10. Criterios de aceptación de Foundation

- [ ] Solución con API, módulos Identity, Directory, Professionals, Scheduling y Appointments, y un proyecto de tests; build correcto; referencias conforme a arquitectura.
- [ ] Aplicación frontend con npm ci, lint y build correctos.
- [ ] Backend inicia en localhost:5080 sin requerir DB ni credenciales.
- [ ] Frontend inicia en localhost:5173 y consulta el health real del backend.
- [ ] OpenAPI de desarrollo disponible; CORS local validado.
- [ ] xUnit y Vitest ejecutan pruebas significativas y pasan.
- [ ] CI declarada y coherente con comandos locales; no depender de secretos.
- [ ] README permite que una integrante clone el repositorio y arranque ambos procesos. AGENTS.md y templates GitHub creados.
- [ ] No se agregaron funcionalidades de negocio, IA, secretos ni datos clínicos.
- [ ] No se modificó infraestructura remota.

## 11. Ejecución y reporte final

Implementá el scaffold completo y validá ejecutando comandos reales. No te limites a devolver un plan. Ante errores recuperables, diagnosticá y corregí dentro del alcance. Si el entorno no permite instalar/restaurar herramientas, continuar las partes posibles y detallar qué no se pudo verificar.

Al finalizar mostrar: árbol resumido, versiones elegidas, decisiones de arquitectura, comandos y resultados de build/tests, prueba del health (si ejecutable), cambios realizados, tareas pendientes para Marcos y bloqueos reales. No afirmar que algo fue probado o desplegado sin evidencia. Detenerse al finalizar Foundation: el siguiente paso será definir y cargar el backlog de funcionalidades con el TL.
