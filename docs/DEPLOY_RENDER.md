# Demo de PuntoMed en Render

Usá el proyecto `puntomed-devlights-app` y el entorno `Demo`. Los datos de este entorno son ficticios. Verificá el CI de `master` y el plan en el dashboard antes de crear servicios. El despliegue inicial se hace manualmente.

| Servicio | Tipo en Render | Configuración |
|---|---|---|
| `puntomed-db` | Render Postgres | PostgreSQL 18, base nueva `puntomed_demo`, en la misma región y workspace que la API. |
| `puntomed-api` | Web Service con Docker | Repositorio de PuntoMed, rama `master`, Root Directory `backend`, Dockerfile Path `./Dockerfile`, Docker Context `.`, Health Check Path `/health`. Usá el `CMD` de la imagen. |
| `puntomed-web` | Static Site | Mismo repositorio y rama, Root Directory `frontend`, Build Command `npm ci && npm run build`, Publish Directory `dist`. |

Para el flujo de este runbook, elegí un plan pago para la API: el **Pre-Deploy Command** y **Shell** lo requieren. Si elegís Postgres Free para la demo, vence a los 30 días y carece de backups. [Docker](https://render.com/docs/docker) · [Raíces del monorepo](https://render.com/docs/monorepo-support) · [Planes gratuitos](https://render.com/docs/free)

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

3. Creá primero el Web Service con estas variables para obtener su ID `srv-…`. En ese primer arranque, `/health` indica que el proceso responde. La demo queda pendiente de migración y aprovisionamiento, con CORS sin el origen del frontend hasta el paso 3.
4. Confirmá en el dashboard que el servicio pertenece a **Demo** y cargá `DemoOperations__Environment=Demo`, `DemoOperations__ServiceId=<ID srv-… de puntomed-api>`, `DemoOperations__DatabaseHost=<host interno esperado>` y `DemoOperations__DatabaseName=<nombre esperado de la base>`. Configurá el **Pre-Deploy Command** y desplegá el commit aprobado. [Pre-deploy](https://render.com/docs/deploys)

   ```sh
   dotnet /app/PuntoMed.API.dll migrate-demo
   ```

El comando verifica los metadatos de Render, el ID esperado del servicio web, la rama `master`, que el despliegue no sea una preview y que el host y la base coincidan con el destino configurado. También comprueba la base y el usuario devueltos por PostgreSQL antes de escribir. Verificá en los logs del pre-deploy que Identity, Directory, Professionals, Scheduling y Appointments terminen con cero migraciones pendientes. [Variables de Render](https://render.com/docs/environment-variables)

## 2. Aprovisionar las cuentas ficticias

1. Cargá temporalmente `DemoOperations__ProvisionEnabled=true` y las siete variables de configuración:

   - `DemoProvisioning__Patient__Email`, `DemoProvisioning__Patient__DisplayName`, `DemoProvisioning__Patient__Password`.
   - `DemoProvisioning__Professional__Email`, `DemoProvisioning__Professional__Password`.
   - `DemoProvisioning__Admin__Email`, `DemoProvisioning__Admin__Password`.

   Usá tres contraseñas distintas de 15 a 128 caracteres. Guardalas directamente en Render y desplegá la configuración para que llegue a **Shell**.
2. Desde **Shell** de `puntomed-api` en **Demo**, ejecutá lo siguiente. [Shell en Render](https://render.com/docs/ssh)

   ```sh
   dotnet /app/PuntoMed.API.dll provision-demo
   ```

3. Verificá tres cuentas, catálogos, el vínculo de la cuenta Professional con **Dra. Sofía Demo** y una agenda inicial con franjas de lunes a viernes de 10:00 a 13:00, hora argentina. Al repetir, las cuentas conservan sus contraseñas y el horario editado o vaciado permanece. Un vínculo profesional incompatible detiene la operación.
4. Retirá la habilitación y las siete variables temporales. Conservá JWT, la conexión interna y las guardas de migración. Los roles y cuentas quedan en la DB. Confirmá los logins sin imprimir contraseñas o tokens.

## 3. Publicar el frontend y verificar la demo

1. En `puntomed-web`, configurá `NODE_VERSION=22.23.5`, como en `frontend/.nvmrc`, y `VITE_API_BASE_URL` con el origen HTTPS público de la API. Esta última variable queda incluida en JavaScript y cambiarla requiere un build nuevo. [Versión de Node](https://render.com/docs/node-version)
2. En **Redirects/Rewrites** añadí un **Rewrite** de `/*` a `/index.html`. Guardá en la API `Cors__AllowedOrigins__0` con el origen HTTPS exacto de `puntomed-web`, sin barra final, y desplegá la API para activar CORS. [Rewrites](https://render.com/docs/redirects-rewrites)
3. Verificá HTTPS y recarga directa en `/profesionales`, `/reservar` y `/admin`. Probá búsqueda, ficha, registro, login, reserva, agenda, cancelación y nueva reserva. Comprobá permisos de los tres roles, vista móvil, catálogo y disponibilidad. Registrá SHA, CI, URLs y resultado en #21. Repetí un deploy y verificá la persistencia de datos.

## Recuperación y prueba local

Las operaciones en una misma base se excluyen mediante un bloqueo de PostgreSQL. Ante un fallo, revisá la fase registrada y corregí la configuración antes de reintentar. Las fases ya confirmadas se conservan. Si el historial no corresponde al artefacto, verificá el destino y la revisión. El código anterior debe ser compatible con el esquema aplicado antes de hacer rollback. Verificá backups y retención en el plan seleccionado.

Desde la raíz, con Docker y PowerShell 7:

```powershell
pwsh -NoProfile -File scripts/test-render-demo.ps1
```

El ensayo usa PostgreSQL 18 descartable, los metadatos simulados de Render y la misma imagen de la API que se publicará. Construye el frontend y sirve `dist` localmente con Nginx para probar las rutas y CORS. En Render ese artefacto lo sirve el Static Site. Los puertos locales son 5089 y 5189. El ensayo comprueba las guardas, ocho migraciones, el bloqueo concurrente, los tres roles, reserva y persistencia tras reejecutar. Las funciones del dashboard y el despliegue real se verifican una vez creados los servicios.
