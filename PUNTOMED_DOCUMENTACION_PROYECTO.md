# PuntoMed
## Plataforma de acceso a servicios de salud

**Documento de visión y alcance del MVP | Bootcamp Full Stack React + .NET**

Versión 2 — 29 de noviembre de 2026 · Nombre provisional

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
| Consultar agenda propia | — | — | Sí | — |
| Administrar catálogos y publicación de perfiles | — | — | — | Sí |

El visitante es una sesión no autenticada, no un cuarto rol. Las cuentas de profesionales y administración se provisionan mediante un proceso controlado por el administrador o datos iniciales demo; el registro público crea únicamente pacientes. No habrá un rol de administrador por establecimiento en esta entrega. Los profesionales actualizan su información, pero los establecimientos se gestionan de forma centralizada.

## 3. Alcance priorizado

P0 es obligatorio para la demo; P1 se aborda únicamente si P0 está integrado y estable; P2 queda como posible ampliación. El diseño visual se acordará en equipo.

| Prioridad | Funcionalidades |
|---|---|
| P0 — Directorio | Catálogo de especialidades, localidades, establecimientos y profesionales. Búsqueda por especialidad/localidad; perfiles con dirección, contacto, cobertura aceptada y atención particular. |
| P0 — Identidad | Registro de pacientes, login, roles y autorización de acciones. |
| P0 — Profesional | Edición del perfil propio y configuración de horarios; agenda de turnos. |
| P0 — Turnos | Consulta de horarios disponibles, reserva confirmada, mis turnos, cancelación y liberación de horario. |
| P0 — Administración | Gestión mínima de especialidades, localidades, establecimientos, coberturas y publicación de profesionales. Los catálogos de referencia pueden partir de datos precargados. |
| P1 — Descubrimiento | Filtro por cobertura, mapa con establecimientos y filtro de guardia declarada. |
| P1 — Gestión | Indicadores básicos y estados Atendido/Ausente. |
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

El visitante entra en la página pública, selecciona una especialidad y localidad y ve los profesionales publicados que coinciden. Cada resultado muestra el nombre, especialidad, establecimiento, dirección, información de contacto, coberturas declaradas y si ofrece atención particular. Puede abrir el perfil y consultar horarios disponibles. Si hay tiempo, puede filtrar por cobertura y ver un mapa de establecimientos.

Ejemplo de demostración (ficticio): buscar Clínica Médica en Corrientes Capital, consultar la Dra. de prueba A y ver dónde atiende. No consultar ni publicar información real de médicos.

### B. Reservar una consulta

El paciente inicia sesión o se registra, elige un profesional y un horario futuro, confirma y ve el turno en su cuenta. La API verifica nuevamente la disponibilidad y registra la reserva. Puede cancelar un turno propio futuro, liberando el horario.

### C. Gestionar el perfil y agenda

El profesional inicia sesión, selecciona especialidad y establecimiento dentro del catálogo permitido, indica coberturas y atención particular, y configura sus días y horarios de atención. Su agenda muestra las reservas propias. Los datos públicos no incluyen información privada del paciente.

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
```

### Guardia (P1)

Algunos establecimientos ficticios pueden declarar que cuentan con guardia 24 horas; esta característica sirve para filtrar el directorio. No representa disponibilidad en tiempo real ni garantiza atención. No se solicitan turnos de guardia ni se toman decisiones clínicas. La demostración debe identificar claramente que los datos son ficticios.

## 5. Reglas funcionales y criterios de éxito

| Regla | Resultado que debe demostrarse |
|---|---|
| Directorio público | Una búsqueda devuelve solo perfiles activos/publicados que coinciden con especialidad y localidad; si no hay resultados, aparece un estado vacío. |
| Información de cobertura | Los perfiles muestran cobertura aceptada y/o particular; no se deduce el estado de afiliación. |
| Disponibilidad | Los horarios libres se calculan dentro del horario configurado; no se presentan horarios pasados u ocupados. |
| Reserva | El backend vuelve a verificar disponibilidad; si dos solicitudes compiten por el mismo slot, solo una puede confirmarse. |
| Cancelación | El paciente puede cancelar exclusivamente su turno futuro; el horario vuelve a quedar disponible. |
| Autorización | Un paciente no puede editar perfiles ajenos ni catálogos; un profesional no puede ver agendas ajenas ni modificar horarios de otro. |
| Publicación | Un profesional o establecimiento inactivo no permite nuevas reservas. No se eliminan reservas existentes silenciosamente. |
| Datos de prueba | Los flujos se demuestran con datos ficticios, sin credenciales versionadas ni información clínica. |

Se validará el comportamiento desde el frontend y en la API. Los errores deben ser comprensibles y no exponer detalles internos. La prevención de reservas simultáneas debe estar respaldada por la persistencia (restricción o estrategia transaccional); no alcanza con ocultar horarios en React.

Estados del turno: Confirmado y Cancelado (P0), Atendido y Ausente (P1). No se reabre un turno cancelado. El estado de atención, si se implementa, es administrativo.

## 6. Arquitectura y stack

**Modular Monolith simplificado:** una API, cinco módulos de negocio y una única base PostgreSQL. Cada módulo contiene Domain, Application e Infrastructure como carpetas internas de un solo proyecto .NET.

| Módulo | Qué contiene |
|---|---|
| Identity | Usuarios, perfiles de paciente, autenticación y roles. |
| Directory | Especialidades, localidades, coberturas, establecimientos y búsqueda de establecimientos. |
| Professionals | Perfiles profesionales, búsqueda de profesionales, relación con especialidad/establecimiento y coberturas. |
| Scheduling | Horarios de atención y disponibilidad. |
| Appointments | Reservas, cancelaciones y agenda. |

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
| ASP.NET Core Web API (.NET 10 previsto) | Backend |
| EF Core + Npgsql | Persistencia PostgreSQL |
| PostgreSQL | Docker para desarrollo. Servicio privado en Railway para Demo. |
| ASP.NET Core Identity + JWT | Autenticación prevista |
| xUnit + Vitest | Pruebas |
| GitHub Issues, Projects, Actions | Gestión y CI |
| Railway | Frontend, API y PostgreSQL en el mismo entorno Demo. |

No usaremos CQRS, MediatR, microservicios, repositorios genéricos ni un Harness complejo. El TL explicará la arquitectura inicial.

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

Cada módulo tendrá su propio DbContext, schema y migraciones cuando sus funcionalidades se implementen. Las relaciones entre módulos son por IDs escalares y servicios/DTOs explícitos. Professionals puede consultar contratos de Directory; Directory no depende de Professionals. Scheduling y Appointments coordinan la disponibilidad y reservas sin acceder a contextos ajenos ni crear referencias circulares. El TL definirá los contratos al redactar los issues. Guardar fechas de reserva en UTC y presentar horario argentino.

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
3. El TL asigna los issues; cada integrante actualiza la rama principal y crea una feature branch por issue, por ejemplo feat/12-valentina-login.
4. Implementar la funcionalidad, ejecutar build/lint/tests y probar el flujo completo.
5. Abrir Pull Request vinculado con Closes #N, aportar evidencia de pruebas, atender los comentarios de Code Review.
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
2. Búsqueda por especialidad y localidad y consulta de un perfil.
3. Registro/login del paciente, selección de un horario y reserva.
4. Agenda del profesional mostrando el turno y cancelación reflejada en disponibilidad.
5. Un ejemplo de administración de catálogos o publicación.
6. Si están terminados: cobertura como filtro, mapa o guardia informativa.
7. Arquitectura Modular Monolith, separación de módulos y evidencia del trabajo en GitHub.

**Criterio de éxito:** demostrar un flujo completo y coherente, desde encontrar un profesional hasta reservar y gestionar una consulta, con permisos correctos, datos ficticios y una experiencia clara. No se necesita un sistema listo para comercializarse.

## 10. Documentación complementaria y próximos pasos

- README.md: instalación local, stack, estructura, reglas de contribución y despliegue.
- PUNTOMED_SCAFFOLD.md: instrucciones de Foundation para Codex, responsabilidad del TL.
- GitHub Issues: fuente de verdad de los requisitos de cada tarea una vez definidos y asignados.
- AGENTS.md y templates: convenciones de implementación y revisión (se generarán con Foundation).

Nombre definitivo, diseño visual, backlog final y asignación de issues quedan pendientes; este documento sirve de referencia común para esas decisiones. La prioridad es que todos podamos participar, aprender y llegar con un MVP estable a la entrega.
