# PuntoMed
## Plataforma de acceso a servicios de salud

**Documento de visión y alcance del MVP | Bootcamp Full Stack React + .NET**

Versión 3 — 11 de diciembre de 2026 · Cierre de funcionalidades del MVP

| Hito | Fecha |
|---|---|
| Inicio Sprint 1 | 30 de noviembre |
| Cierre de funcionalidades | 11 de diciembre |
| Entrega | 14 de diciembre |
| Presentación | 18 de diciembre |

Equipo: **Marcos, Valentina, Priscila y Gianella**.

---

## 1. ¿Qué problema queremos resolver?

Encontrar un profesional de salud, saber dónde atiende, conocer sus horarios o las coberturas que acepta puede requerir consultar varios sitios, directorios, llamadas o mensajes. Esta dificultad también puede afectar a quienes necesitan atención particular, sin obra social o prepaga.

Nuestra propuesta es centralizar esta información en una plataforma fácil de consultar, y complementar la búsqueda con la posibilidad de gestionar turnos dentro de la aplicación.

### Visión

Facilitar la búsqueda de profesionales y establecimientos de salud, independientemente de la cobertura médica de la persona, y permitirle solicitar una consulta con un profesional que tenga disponibilidad.

### Propuesta de valor

- **Para pacientes:** encontrar profesionales por especialidad y localidad, consultar dónde atienden, conocer sus coberturas y reservar un turno.
- **Para profesionales:** mantener su perfil y disponibilidad, y organizar su agenda desde un único lugar.
- **Para la administración:** mantener actualizados los catálogos de especialidades, coberturas y establecimientos, y supervisar los perfiles publicados.

El producto no se limita a una cartilla informativa ni pertenece a un único consultorio. Conecta varios establecimientos y profesionales dentro de una plataforma común.

Es un **MVP académico**, no un servicio médico operativo. Usaremos datos ficticios y no ofreceremos diagnósticos, indicaciones clínicas ni asistencia de emergencia.

## 2. Roles y permisos

| Funcionalidad | Visitante | Paciente | Profesional | Admin |
|---|:---:|:---:|:---:|:---:|
| Consultar directorio y perfiles publicados | Sí | Sí | Sí | Sí |
| Consultar disponibilidad pública de profesionales | Sí | Sí | Sí | Sí |
| Reservar y cancelar sus propios turnos | — | Sí | — | — |
| Consultar sus propios turnos | — | Sí | — | — |
| Editar perfil profesional propio | — | — | Sí | — |
| Configurar disponibilidad propia | — | — | Sí | — |
| Consultar agenda y totales propios | — | — | Sí | — |
| Marcar turnos propios finalizados como Atendido o Ausente | — | — | Sí | — |
| Administrar catálogos y publicación de perfiles | — | — | — | Sí |

El visitante es una sesión no autenticada, no un cuarto rol. Las cuentas de profesionales y administración se provisionan mediante un proceso controlado por el administrador o datos iniciales demo; el registro público crea únicamente pacientes. No habrá un rol de administrador por establecimiento en esta entrega. Los profesionales actualizan su información, pero los establecimientos se gestionan de forma centralizada.

## 3. Alcance priorizado

P0 y P1 están integrados en el MVP de Demo. P2 queda como posible ampliación después de la entrega.

| Prioridad | Funcionalidades |
|---|---|
| P0 — Directorio | Catálogo de especialidades, localidades, establecimientos y profesionales. Búsqueda por especialidad/localidad; perfiles con dirección, contacto, cobertura aceptada y atención particular. |
| P0 — Identidad | Registro de pacientes, login, roles y autorización de acciones. |
| P0 — Profesional | Edición del perfil propio y configuración de horarios; agenda de turnos. |
| P0 — Turnos | Consulta de horarios disponibles, reserva confirmada, mis turnos, cancelación y liberación de horario. |
| P0 — Administración | Gestión mínima de especialidades, localidades, establecimientos, coberturas y publicación de profesionales. Los catálogos de referencia pueden partir de datos precargados. |
| P1 — Descubrimiento | Filtro por cobertura, mapa con establecimientos y filtro de guardia declarada. |
| P1 — Gestión | Totales diarios de turnos confirmados y cancelados en la agenda, y registro de los estados Atendido y Ausente. |
| P2 — Mejoras | Geolocalización, búsqueda por distancia, SignalR, excepciones de horarios, recordatorios por email y administración autónoma de establecimientos. |

### Simplificaciones del MVP

- Un establecimiento principal y una especialidad por profesional.
- Cada establecimiento tiene una localidad y dirección; varios profesionales pueden atender allí.
- Un profesional puede aceptar varias coberturas y/o atención particular.
- Coberturas y localidades inicialmente precargadas, sin consultar servicios externos.
- Búsqueda por localidad y especialidad mediante filtros combinables; no hace falta geolocalización.
- Turnos de 30 minutos, dentro de un horario semanal configurado. Si el espacio está libre, la reserva se confirma directamente.
- Sin pagos ni validación de afiliaciones. Que una cobertura figure en un perfil es información declarada, no una garantía de autorización o cobertura del servicio.
- Una única plataforma y base de datos, sin multitenancy.
- Datos, contactos, ubicaciones y usuarios de demostración ficticios.

### Fuera de alcance

Historias clínicas, diagnósticos, recetas, facturación, seguros integrados, pagos, telemedicina, IA, sistema de emergencias, turnos de guardia y triage. No incorporar estas funcionalidades durante el bootcamp.

## 4. Experiencia del usuario

### A. Encontrar un profesional

El visitante puede combinar especialidad, localidad y cobertura en **Profesionales**. Puede abrir una ficha publicada para ver el lugar de atención, los datos de contacto, las coberturas declaradas, la atención particular y los horarios libres. En **Centros médicos** puede filtrar por guardia 24 hs declarada y abrir el mapa de los resultados que tengan coordenadas ficticias.

En la Demo, buscá Cardiología en Corrientes y abrí la ficha de **Dra. Sofía Demo** para ver dónde atiende.

### B. Reservar una consulta

El paciente puede elegir un profesional y un horario futuro antes de iniciar sesión o registrarse. Al volver, se conserva la selección y se informa si el horario dejó de estar disponible. La API verifica el horario al confirmar y guarda la reserva. El paciente ve el resultado en **Mis turnos** y puede cancelar una reserva propia futura, liberando el horario para una nueva reserva.

### C. Gestionar el perfil y agenda

El profesional inicia sesión, selecciona especialidad y establecimiento dentro del catálogo permitido, indica coberturas y atención particular, y configura sus días y horarios de atención. Su agenda muestra las reservas propias y los totales de confirmados y cancelados para el día seleccionado. Puede marcar como **Atendido** o **Ausente** un turno confirmado que ya terminó. El cambio se guarda en la agenda y se muestra al paciente en **Mis turnos**. Los datos públicos no incluyen información privada del paciente.

### D. Administrar la plataforma

El administrador inicia sesión, mantiene los catálogos y habilita o deshabilita perfiles profesionales. Los registros inactivos no aparecen como resultados disponibles. No es un administrador de cada clínica.

```mermaid
flowchart TD
    A["Buscar profesional"] --> B["Ver perfil y lugar de atención"]
    B --> C["Consultar horarios"]
    C --> D["Iniciar sesión como paciente"]
    D --> E["Confirmar reserva"]
    E --> F["Mis turnos"]
    E --> G["Agenda del profesional"]
    F --> H["Cancelar turno futuro"]
    H --> I["Horario disponible para una nueva reserva"]
    G --> J["Marcar un turno finalizado como Atendido o Ausente"]
    J --> F
```

### Guardia (P1)

Algunos establecimientos ficticios pueden declarar que cuentan con guardia 24 horas; esta característica sirve para filtrar el directorio. No representa disponibilidad en tiempo real ni garantiza atención. No se solicitan turnos de guardia ni se toman decisiones clínicas. La demostración debe identificar claramente que los datos son ficticios.

## 5. Reglas funcionales y criterios de éxito

| Regla | Resultado que debe demostrarse |
|---|---|
| Directorio público | La búsqueda devuelve perfiles activos y publicados que coinciden con los filtros. Si no hay resultados, aparece un estado vacío. |
| Información de cobertura | Se puede filtrar por cobertura. Los perfiles muestran lo que el profesional declaró aceptar, incluida la atención particular cuando corresponda. |
| Mapa y guardia declarada | El mapa muestra marcadores de centros con coordenadas. Los centros con y sin coordenadas siguen en el listado según los filtros. El aviso identifica los datos de guardia como ficticios. |
| Disponibilidad | Los horarios libres se calculan dentro del horario configurado; no se presentan horarios pasados u ocupados. |
| Reserva | El backend vuelve a verificar la disponibilidad. Si dos solicitudes compiten por el mismo horario, solo una puede confirmarse. |
| Cancelación | El paciente puede cancelar exclusivamente su turno propio, futuro y confirmado. El horario queda disponible para otra reserva. |
| Registro de asistencia | El profesional registra una sola decisión de asistencia sobre un turno propio, confirmado y finalizado. El estado se conserva y el paciente lo ve en **Mis turnos**. |
| Autorización | Un paciente no puede editar perfiles ajenos ni catálogos; un profesional no puede ver agendas ajenas ni modificar horarios de otro. |
| Publicación | Un profesional o establecimiento inactivo no permite nuevas reservas. No se eliminan reservas existentes silenciosamente. |
| Datos de prueba | Los flujos se demuestran con datos ficticios, sin credenciales versionadas ni información clínica. |

El recorrido se verifica desde el frontend y la API. La prueba de concurrencia usa PostgreSQL real y comprueba que, ante dos solicitudes simultáneas, quede una sola reserva confirmada.

Una reserva nace como **Confirmado**. Puede pasar a **Cancelado** antes de comenzar o a **Atendido** o **Ausente** una vez finalizada. Son estados administrativos del turno. Si un horario se reserva después de una cancelación, se crea otro turno.

## 6. Arquitectura y stack

**Modular Monolith simplificado:** una API, cinco módulos de negocio y una única base PostgreSQL. Cada módulo contiene Domain, Application e Infrastructure como carpetas internas de un solo proyecto .NET.

| Módulo | Qué contiene |
|---|---|
| Identity | Usuarios, perfiles de paciente, autenticación y roles. |
| Directory | Especialidades, localidades, coberturas, establecimientos y búsqueda de establecimientos. |
| Professionals | Perfiles profesionales, búsqueda de profesionales, relación con especialidad/establecimiento y coberturas. |
| Scheduling | Horarios de atención y disponibilidad. |
| Appointments | Reservas, cancelaciones, agenda, totales diarios y registro de asistencia. |

```mermaid
flowchart TD
    UI["React + TypeScript"] --> API["ASP.NET Core Web API"]
    API --> ID["Identity"]
    API --> DIR["Directory"]
    API --> PRO["Professionals"]
    API --> SCH["Scheduling"]
    API --> APP["Appointments"]
    ID --> DB[("PostgreSQL")]
    DIR --> DB
    PRO --> DB
    SCH --> DB
    APP --> DB
```

| Tecnología | Uso |
|---|---|
| React + Vite + TypeScript | Frontend |
| Tailwind CSS + React Router | Estilos y navegación |
| Leaflet + OpenStreetMap | Mapa público de establecimientos |
| ASP.NET Core Web API (.NET 10) | Backend |
| EF Core + Npgsql | Persistencia PostgreSQL |
| PostgreSQL | Docker para desarrollo y Render Postgres en la red privada de Demo. |
| ASP.NET Core Identity + JWT | Autenticación y roles |
| xUnit + Vitest | Pruebas |
| GitHub Issues, Projects, Actions | Gestión y CI |
| Render | Frontend, API y PostgreSQL en el mismo entorno Demo. |

Los controllers manejan HTTP y delegan en los servicios de aplicación de cada módulo.

### Modelo conceptual inicial (referencia para el backlog)

| Módulo / schema | Entidad | Datos principales |
|---|---|---|
| identity | User | Id, email, credenciales gestionadas por Identity, rol, activo |
| identity | Patient | Id, UserId, nombre |
| directory | Specialty | Id, nombre, activo |
| directory | Location | Id, localidad, provincia |
| directory | Establishment | Id, LocationId, nombre, dirección, contacto, activo; coordenadas y guardia declarada (P1) |
| directory | Coverage | Id, nombre, activo |
| professionals | Professional | Id, UserId, SpecialtyId, EstablishmentId, nombre, contacto profesional, aceptaParticular, publicado/activo |
| professionals | ProfessionalCoverage | ProfessionalId, CoverageId |
| scheduling | WorkingSchedule | Id, ProfessionalId, día de semana, desde/hasta |
| appointments | Appointment | Id, PatientId, ProfessionalId, StartsAt, EndsAt, Status, CreatedAt |

Cada módulo tiene su propio DbContext, schema e historial de migraciones. Las relaciones entre módulos usan IDs escalares y contratos públicos. Professionals consulta Directory mediante esos contratos. Scheduling y Appointments coordinan disponibilidad y reservas mediante sus interfaces públicas. Appointments serializa la confirmación por profesional con un bloqueo transaccional de PostgreSQL. Las fechas se guardan en UTC y se muestran en hora argentina.

## 7. Organización del equipo

Asignación inicial propuesta, a confirmar en el backlog según disponibilidad y dependencias:

| Integrante | Foco inicial |
|---|---|
| Marcos | Foundation, arquitectura, infraestructura, integración, Appointments y revisiones. |
| Valentina | Identity, autenticación, roles y pantallas del paciente. |
| Priscila | Professionals, perfiles, coberturas y apoyo a Scheduling. |
| Gianella | Directory, establecimientos, filtros, búsqueda y apoyo a Scheduling. |

Todas las asignaciones funcionales son Full Stack. Cada persona desarrolla una funcionalidad de principio a fin (datos, servicio, endpoint, UI, pruebas); las fronteras de módulos no son propiedad exclusiva de una integrante. Scheduling se distribuye según dependencias y capacidad con acompañamiento del TL. No se decide todavía el reparto definitivo de issues.

### Flujo de trabajo

1. Marcos publica una Foundation compilable y prepara el GitHub Project.
2. Cada issue tiene objetivo, historia de usuario, alcance y exclusiones, criterios verificables, dependencias, subtareas frontend/backend y pruebas.
3. Cada integrante actualiza `master` y crea una rama por issue con el prefijo que corresponda, como `feat/12-valentina-login`, `fix/…` o `chore/…`.
4. Implementar la funcionalidad, ejecutar build/lint/tests y probar el flujo completo.
5. Abrir un Pull Request, aportar evidencia de pruebas y atender los comentarios de revisión. Usar `Closes #N` cuando el PR completa el issue.
6. Hacer merge con aprobación y CI correcto; actualizar el Project.

El README explica cómo levantar el proyecto y AGENTS.md contiene convenciones para asistentes de código. Codex u otro asistente puede ayudar, pero el implementador debe comprender el resultado y los reviewers deben verificarlo. Los templates no sustituyen los criterios de aceptación del issue.

GitHub Project: vista Backlog (tabla) y Sprint Board (tablero). Estados Backlog → Ready → In Progress → In Review → Done. Prioridades P0/P1/P2, Sprint, Size S/M/L, responsable, módulo y PR vinculado. Label blocked si existe una dependencia sin resolver. Mantener una tarea principal en progreso por integrante.

## 8. Cronograma de entrega

| Fase | Fechas de 2026 | Resultado esperado |
|---|---|---|
| Definición | 28–29 nov. | Alcance, visión, repo, arquitectura y organización |
| Sprint 1 — Foundation | 30 nov.–3 dic. | Repositorio base, CI, instalación local, Identity, catálogos iniciales y primer flujo desplegado |
| Sprint 2 — Core Business | 4–8 dic. | Directorio, búsqueda, perfiles, horarios y reserva integrada |
| Sprint 3 — MVP Completion | 9–11 dic. | Mis turnos, cancelación, agenda, administración, integración y P1 si hay capacidad |
| Estabilización | 12–13 dic. | Testing de flujos, correcciones, UX, documentación y verificación del despliegue |
| Entrega | 14 dic. | MVP estable |
| Preparación demo | 15–17 dic. | Datos demo, preparación y ensayo |
| Presentación | 18 dic. | Explicación del problema, solución, demo y arquitectura |

Feature freeze: 11 de diciembre. Después solo correcciones y estabilización. Si surgen atrasos, se recortan P2 y P1 antes de quitar el flujo esencial.

## 9. Qué mostraremos en la presentación

1. La problemática de encontrar atención y la propuesta de valor.
2. Búsqueda por especialidad, localidad y cobertura, y consulta de un perfil.
3. Selección de un horario, inicio de sesión o registro del paciente y confirmación de la reserva.
4. La reserva en la agenda del profesional, la cancelación por el paciente y una nueva reserva del mismo horario.
5. Registro de Atendido y Ausente en la agenda, y consulta de esos estados en **Mis turnos**.
6. Un ejemplo de administración de catálogos o publicación, y consulta pública del mapa y la guardia declarada.
7. Arquitectura Modular Monolith, separación de módulos y evidencia del trabajo en GitHub.

**Criterio de éxito:** demostrar un flujo completo y coherente, desde encontrar un profesional hasta reservar y gestionar una consulta, con permisos correctos, datos ficticios y una experiencia clara. No se necesita un sistema listo para comercializarse.

## 10. Documentación complementaria y seguimiento

- Instalación local, estructura y recorrido de prueba. [README](README.md)
- Operación, migraciones y verificación de la Demo. [Guía de Render](docs/DEPLOY_RENDER.md)
- Decisiones e instrucciones iniciales de Foundation. [Scaffold](PUNTOMED_SCAFFOLD.md)
- Convenciones de implementación y revisión. [AGENTS.md](AGENTS.md) · [Template de PR](.github/pull_request_template.md)
- Requisitos y estado de cada tarea. [GitHub Issues](https://github.com/MarcosArielFontenla/puntomed-devlights-app/issues) · [Estabilización y entrega](https://github.com/MarcosArielFontenla/puntomed-devlights-app/issues/21)
