# Demo de PuntoMed en Render

Usá el proyecto `puntomed-devlights-app` y el entorno `Demo`, con datos ficticios. La versión verificada el 11/12/2026 es `f4b3042`. Verificá el CI del commit que vas a desplegar antes de actualizar los dos servicios. [Web Demo](https://puntomed-web.onrender.com) · [Health de la API](https://puntomed-api.onrender.com/health) · [CI de la revisión validada](https://github.com/MarcosArielFontenla/puntomed-devlights-app/actions/runs/48791800375)

| Servicio | Tipo en Render | Configuración |
|---|---|---|
| `puntomed-db` | Render Postgres | PostgreSQL 18, base nueva `puntomed_demo`, en la misma región y workspace que la API. |
| `puntomed-api` | Web Service con Docker | Repositorio de PuntoMed, rama `master`, Root Directory `backend`, Dockerfile Path `./Dockerfile`, Docker Context `.`, Health Check Path `/health`. Usá el `CMD` de la imagen. |
| `puntomed-web` | Static Site | Mismo repositorio y rama, Root Directory `frontend`, Build Command `npm ci && npm run build`, Publish Directory `dist`. |

La API de Demo usa el plan Free. Las operaciones de base se ejecutan temporalmente mediante **Docker Command**. Render reserva **Pre-Deploy Command** y **Shell** para instancias pagas. En Free, la API entra en reposo con la inactividad y PostgreSQL expira a los 30 días. El plan de base gratuito carece de backups administrados. [Docker](https://render.com/docs/docker) · [Raíces del monorepo](https://render.com/docs/monorepo-support) · [Render Free](https://render.com/docs/free)

## 1. Crear Postgres y la API

1. Creá `puntomed-db`. En **Info → Networking** eliminá todas las entradas de acceso externo. En **Connect → Internal** identificá el host, puerto, base, usuario y contraseña. [Render Postgres](https://render.com/docs/postgresql-creating-connecting)
2. En el formulario de `puntomed-api` elegí la misma región y activá el modo manual con **Auto-Deploy → Off**. Cargá la configuración inicial en **Environment**. La imagen escucha en el `PORT` asignado por Render.

| Variable de `puntomed-api` | Valor |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `PGHOST` | Host de **Connect → Internal** de `puntomed-db`, por ejemplo un nombre corto `dpg-…-a`. |
| `PGPORT` | Puerto interno (habitualmente `5432`). |
| `PGDATABASE`, `PGUSER`, `PGPASSWORD` | Base, usuario y contraseña internos que muestra Render. Cargá la contraseña directamente en **Environment**. |
| `Jwt__Issuer`, `Jwt__Audience` | `PuntoMed.Demo` y `PuntoMed.Api.Demo`. |
| `Jwt__SigningKey` | Secreto exclusivo de Demo con al menos 32 bytes aleatorios codificados en Base64. |
| `Directory__SeedDemoData`, `Professionals__SeedDemoData` | `false`. |

`ConnectionStrings__DefaultConnection` tiene prioridad cuando está configurada. Dejala sin definir en Render para que Npgsql construya la cadena con los cinco valores `PG*`. El campo **Internal Database URL** de Render es una URI PostgreSQL. Esta configuración usa los campos individuales.

3. Creá el Web Service con estas variables para obtener su ID `srv-…`. En ese primer arranque, `/health` comprueba que el proceso responde. Los catálogos y flujos autenticados requieren las migraciones y el aprovisionamiento del paso siguiente.
4. En **Environment**, guardá las cuatro variables permanentes de destino con **Save only**. [Variables de Render](https://render.com/docs/environment-variables)

| Variable | Valor |
|---|---|
| `DemoOperations__Environment` | `Demo` |
| `DemoOperations__ServiceId` | ID `srv-…` de `puntomed-api` |
| `DemoOperations__DatabaseHost` | Mismo host interno corto que `PGHOST` |
| `DemoOperations__DatabaseName` | Mismo nombre que `PGDATABASE` |

`migrate-demo` valida los metadatos del servicio, la rama `master`, el host interno y la base esperados. Antes de escribir, comprueba la base y el usuario con PostgreSQL. Aplica solo las migraciones pendientes de Identity, Directory, Professionals, Scheduling y Appointments.

## 2. Migrar y aprovisionar una Demo nueva

1. Cargá temporalmente `DemoOperations__ProvisionEnabled=true` y las siete variables de cuentas en **Environment**.

   - `DemoProvisioning__Patient__Email`, `DemoProvisioning__Patient__DisplayName`, `DemoProvisioning__Patient__Password`.
   - `DemoProvisioning__Professional__Email`, `DemoProvisioning__Professional__Password`.
   - `DemoProvisioning__Admin__Email`, `DemoProvisioning__Admin__Password`.

   Usá correos ficticios y tres contraseñas distintas de 15 a 128 caracteres. Guardá los valores directamente en Render con **Save only**.
2. En **Settings → Deploy → Docker Command**, pegá esta línea tal cual, sin agregar comillas.

   ```sh
   /bin/sh -c dotnet /app/PuntoMed.API.dll migrate-demo && dotnet /app/PuntoMed.API.dll provision-demo && exec dotnet /app/PuntoMed.API.dll --urls http://0.0.0.0:${PORT:-10000}
   ```

3. En **Deploys**, usá **Manual Deploy** para desplegar el commit objetivo si guardar el Docker Command levantó otra revisión. Esperá **Live** y revisá los logs de ese SHA. Además de los cinco contextos con `0 pendientes`, verificá las tres cuentas, los catálogos, el vínculo del Professional con **Dra. Sofía Demo** y las franjas iniciales de lunes a viernes de 10:00 a 13:00, hora argentina. Al repetir, se conservan las cuentas y sus contraseñas, y también el horario editado o vaciado. Un vínculo incompatible detiene la operación.
4. Dejá **Docker Command** vacío, quitá `DemoOperations__ProvisionEnabled` y las siete variables de cuentas, y desplegá. Conservá JWT, la conexión interna y las cuatro variables de destino. Confirmá los logins con las credenciales guardadas por el equipo.

En un plan pago, la misma inicialización puede ejecutarse con `dotnet /app/PuntoMed.API.dll migrate-demo` en **Pre-Deploy Command**, y luego `dotnet /app/PuntoMed.API.dll provision-demo` desde **Shell** con las variables temporales activas. [Pre-Deploy](https://render.com/docs/deploys#pre-deploy-command) · [Shell](https://render.com/docs/ssh)

## 3. Publicar el frontend y verificar la demo

1. En `puntomed-web`, configurá `NODE_VERSION=22.23.5`, como en `frontend/.nvmrc`, y `VITE_API_BASE_URL` con el origen HTTPS público de la API. Esta última variable queda incluida en JavaScript y cambiarla requiere un build nuevo. [Versión de Node](https://render.com/docs/node-version)
2. En **Redirects/Rewrites** añadí un **Rewrite** de `/*` a `/index.html`. Guardá en la API `Cors__AllowedOrigins__0` con el origen HTTPS exacto de `puntomed-web`, sin barra final, y desplegá la API para activar CORS. [Rewrites](https://render.com/docs/redirects-rewrites)
3. En **puntomed-web → Deploys → Manual Deploy**, desplegá el commit objetivo y verificá el SHA junto a **Live**. El frontend y la API tienen historiales y configuraciones de Auto-Deploy independientes. [Despliegue manual](https://render.com/docs/deploys#manual-deploys)

## 4. Actualizar una Demo existente

1. Corroborá que la API esté conectada a `puntomed-db` en **Demo** y que las cuatro variables de destino sigan configuradas. Para aplicar las migraciones pendientes conservando las cuentas, usá este **Docker Command** temporal.

   ```sh
   /bin/sh -c dotnet /app/PuntoMed.API.dll migrate-demo && exec dotnet /app/PuntoMed.API.dll --urls http://0.0.0.0:${PORT:-10000}
   ```

2. Guardar el Docker Command puede levantar de nuevo el commit que ya estaba **Live**. En **Deploys → Manual Deploy**, elegí **Deploy latest commit** si la revisión objetivo es la última de `master`, o **Deploy a specific commit** para elegir su SHA. Si al guardar arrancó otro deploy, esperá su resultado antes de iniciar el objetivo. Elegir un commit específico desde el dashboard deja Auto-Deploy desactivado en ese servicio. [Desplegar un commit específico](https://render.com/docs/deploys#deploying-a-specific-commit)
3. En los logs del **commit objetivo**, confirmá `actualizado, 0 pendientes` para los cinco contextos. Desde el primer deploy, las revisiones de cierre agregaron `AddEstablishmentEmergency24h` y `AddEstablishmentCoordinates` en Directory y `AddAppointmentAttendanceStatuses` en Appointments. Los logs indican cuáles se aplican en cada actualización.
4. Vaciá **Docker Command** y guardá. Confirmá que el mismo SHA quede **Live** y que `/health` responda HTTP 200. Luego [actualizá el frontend](#3-publicar-el-frontend-y-verificar-la-demo) al mismo commit.

Si cambió el código de la API pero todas las migraciones del candidato ya están aplicadas, desplegá con el Docker Command vacío. `provision-demo` se reserva para preparar los datos y cuentas de una Demo.

### Verificar las coordenadas de los centros demo

Para el catálogo existente de 12 centros, seguí el paso 4 con la API que incluye `20261216223357_CompleteDemoCenterCoordinates`. Solo hace falta `migrate-demo`. La migración completa pares vacíos de siete establecimientos activos identificados por nombre, dirección, localidad y provincia. Conserva las ubicaciones anteriores y no crea centros. Al revertir la migración se conservan los datos para evitar borrar coordenadas previas.

Abrí [Centros médicos](https://puntomed-web.onrender.com/centros), limpiá los filtros y recargá. Con el catálogo del 16/12/2026 debe decir **12 de 12 centros con ubicación en el mapa**. Abrí **Ver mapa** y desplegá el listado de marcadores cercanos. Si el total difiere, revisá los campos `latitude` y `longitude` en el [catálogo público](https://puntomed-api.onrender.com/api/directory/establishments) y si cambiaron las direcciones. Una base nueva con solo el catálogo inicial muestra 6 de 6.

## 5. Verificar la versión desplegada

1. Confirmá **Live** y el SHA en API y web. Abrí las rutas públicas y recargá directamente `/centros`, `/profesionales` y `/profesional/agenda` para comprobar el rewrite de la SPA. [Web Demo](https://puntomed-web.onrender.com)
2. Revisá el catálogo público. El catálogo inicial tiene seis centros, cinco con coordenadas ficticias. En `/centros` debe aparecer **Ver mapa** cuando los resultados incluyan coordenadas. Probá un marcador y abrí la ficha correcta. Si el frontend muestra el filtro de guardia pero la API omite `latitude`, `longitude` y `hasEmergency24h`, compará el SHA de la API con el de la web. [Catálogo de la API](https://puntomed-api.onrender.com/api/directory/establishments/search)
3. Probá el [recorrido por rol](../README.md#recorrido-de-prueba). Para Atendido y Ausente, usá dos turnos demo propios y confirmados que ya terminaron. Verificá que los estados se conserven al volver a entrar y aparezcan en **Mis turnos** del paciente.
4. Registrá SHA, CI, URLs y resultados en [el issue #21](https://github.com/MarcosArielFontenla/puntomed-devlights-app/issues/21).

## Recuperación y prueba local

Las operaciones en una misma base se excluyen mediante un bloqueo de PostgreSQL. Ante un fallo, revisá la fase registrada y corregí la configuración antes de reintentar. Las fases ya confirmadas se conservan. Si el historial no corresponde al artefacto, verificá el destino y la revisión. El código anterior debe ser compatible con el esquema aplicado antes de hacer rollback. Verificá backups y retención en el plan seleccionado.

Desde la raíz, con Docker y PowerShell 7:

```powershell
pwsh -NoProfile -File scripts/test-render-demo.ps1
```

El ensayo usa PostgreSQL 18 descartable, metadatos simulados de Render y el Dockerfile de la API. Construye el frontend y sirve `dist` con Nginx para probar las rutas y CORS en los puertos locales 5089 y 5189. Comprueba las guardas de destino, los cinco historiales de migraciones, el bloqueo concurrente, los tres roles, la reserva y la persistencia al reejecutar. Para verificar un despliegue en Render, seguí también el paso 5.
