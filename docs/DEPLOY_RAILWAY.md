# Demo de PuntoMed en Railway

Proyecto `puntomed-devlights-app`, entorno `Demo`. El navegador usa los dominios HTTPS de `puntomed-web` y `puntomed-api`. La API y sus comandos operativos acceden por red privada a `puntomed-db`.

## Configuración en Railway

En el selector superior, confirmá el proyecto y el entorno **Demo**. Revisá con el TL el plan, los límites, el costo del volumen y la retención de backups antes de aplicar cambios. En **Review changes**, verificá la configuración y la rama que se va a desplegar.

| Servicio | Fuente y raíz | Red | Health check |
|---|---|---|---|
| `puntomed-db` | PostgreSQL con volumen persistente. Confirmá el nombre real de la base y la versión. Se probó PostgreSQL 17. | Privada. Verificá en **Settings → Networking** que no haya TCP Proxy público. | Verificación por consultas desde la API. |
| `puntomed-api` | Repo `MarcosArielFontenla/puntomed-devlights-app`, `master`, Root Directory `/backend`. | Dominio HTTPS público y red privada para la DB. | `/health` |
| `puntomed-web` | Mismo repo y rama, Root Directory `/frontend`. | Dominio HTTPS público. | `/health` |

Railway detecta los Dockerfiles en cada raíz. Dejá que los contenedores usen su arranque por defecto y el `PORT` de Railway. Durante el bootstrap, usá despliegues manuales y verificá el CI y el SHA elegido antes de publicar. Si habilitás autodeploy de `master` más adelante, activá **Wait for CI**. [Configuración de autodeploy](https://docs.railway.com/deployments/github-autodeploys) Si hace falta, reservá los dominios o configurá primero el backend y aplicá CORS cuando conozcas el dominio final de la web. [Monorepo](https://docs.railway.com/deployments/monorepo) · [Dockerfiles](https://docs.railway.com/builds/dockerfiles) · [PostgreSQL](https://docs.railway.com/databases/postgresql)

### Variables de `puntomed-api`

Las referencias de esta tabla se crean en **Variables** del backend en Demo. Si los nombres o el puerto de PostgreSQL en Railway difieren, verificá y usá los valores reales. `ConnectionStrings__DefaultConnection` tiene prioridad para conservar la configuración local. En Railway se recomienda omitir esa variable y usar las cinco referencias.

| Variable | Valor |
|---|---|
| `PGHOST` | `${{puntomed-db.RAILWAY_PRIVATE_DOMAIN}}` |
| `PGPORT` | `${{puntomed-db.PGPORT}}` |
| `PGDATABASE` | `${{puntomed-db.PGDATABASE}}` |
| `PGUSER` | `${{puntomed-db.PGUSER}}` |
| `PGPASSWORD` | `${{puntomed-db.PGPASSWORD}}` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `Jwt__Issuer` | `PuntoMed.Demo` |
| `Jwt__Audience` | `PuntoMed.Api.Demo` |
| `Jwt__SigningKey` | Secreto de Demo generado criptográficamente con al menos 32 bytes aleatorios, codificados en Base64 y guardados en Railway. |
| `Cors__AllowedOrigins__0` | Origen HTTPS exacto de `puntomed-web`, sin barra final. |
| `Directory__SeedDemoData`, `Professionals__SeedDemoData` | `false` |
| `DemoOperations__ProjectId`, `DemoOperations__EnvironmentId` | IDs del proyecto y entorno **Demo** verificados en Railway. Escribilos como valores esperados independientes. |
| `DemoOperations__DatabaseHost`, `DemoOperations__DatabaseName` | Host privado exacto de `puntomed-db` y nombre real de la DB vacía Demo. Escribilos como valores esperados independientes. |

Los comandos exigen que coincidan los IDs esperados con los metadatos del servicio, además del nombre `Demo`, el servicio `puntomed-api`, el host privado `.railway.internal` y la base. La API conserva el comportamiento de salud y los comandos locales con sus guardas. [Variables y referencias](https://docs.railway.com/variables/reference)

### Variables de `puntomed-web`

Configurá `VITE_API_BASE_URL` con el origen HTTPS público real de `puntomed-api` antes del build. Cambiar ese valor requiere recompilar. El Dockerfile usa Node 22 y Nginx, que sirve los assets y entrega el HTML de React Router en rutas como `/reservar` y `/admin`. Los assets inexistentes responden 404. La URL se incluye en JavaScript público.

## Orden de release

1. Con el commit aprobado y el destino verificado, configurá en `puntomed-api` el **Pre-Deploy Command** `dotnet /app/PuntoMed.API.dll migrate-demo` y un timeout de 300 segundos. El proceso valida los historiales y migra Identity, Directory, Professionals, Scheduling y Appointments en ese orden. Un fallo bloquea el deploy. Confirmá que los cinco contextos terminan con cero pendientes. [Pre-deploy de Railway](https://docs.railway.com/deployments/pre-deploy-command)
2. Una vez activa la API, prepará temporalmente `DemoOperations__ProvisionEnabled=true` y las variables de cada cuenta en `puntomed-api`: `DemoProvisioning__Patient__Email`, `DemoProvisioning__Patient__Password`, `DemoProvisioning__Patient__DisplayName`, `DemoProvisioning__Professional__Email`, `DemoProvisioning__Professional__Password`, `DemoProvisioning__Admin__Email` y `DemoProvisioning__Admin__Password`. Usá correos ficticios y tres contraseñas distintas de 15 a 128 caracteres. Aplicá estos cambios al servicio para que la instancia SSH reciba las variables.
3. Entrá a la instancia de Demo con la CLI autenticada y confirmá el destino. Ejecutá el comando de aprovisionamiento explícitamente una vez. [Railway SSH](https://docs.railway.com/cli/ssh)

   ```sh
   railway ssh --project ID_PROYECTO --environment Demo --service puntomed-api -- dotnet /app/PuntoMed.API.dll provision-demo
   ```

4. El aprovisionamiento crea o valida los roles y las cuentas, carga los catálogos ficticios y vincula la cuenta Professional al crear el perfil de **Dra. Sofía Demo**. Inicializa sus franjas de lunes a viernes de 10:00 a 13:00 (Argentina). Si el perfil ya está asociado a la cuenta configurada, se conserva. Si hay un perfil previo del mismo nombre vinculado a otro identificador, el comando se detiene para revisión. Las cuentas existentes conservan sus contraseñas. Un horario editado o vaciado se conserva. La demo empieza con los turnos disponibles para reservar por el flujo de Patient.
5. Retirá la habilitación de aprovisionamiento y las siete variables temporales de cuentas. Conservá el JWT y la conexión de runtime. Tras aplicar, comprobá catálogos, los tres logins, perfil propio, agenda y disponibilidad. La habilitación temporal es independiente del pre-deploy de migraciones.
6. Publicá `puntomed-web` con el origen de la API. Probá HTTPS, CORS desde el navegador, recarga de rutas y el recorrido del #15. Repetí el deploy de la misma revisión y verificá que los historiales sigan al día y se conserven los datos.

## Recuperación y evidencia

- Operaciones de Demo se excluyen entre sí por base. Ante un fallo, revisá la fase registrada. Las fases ya confirmadas se conservan. Corregí la causa y repetí el comando desde el principio. Los roles y las tres cuentas se escriben en una transacción propia. Directory, perfiles y horarios tienen sus propios límites de persistencia.
- Si el historial contiene revisiones ajenas al artefacto, verificá la base y el commit antes de actuar. Para una interrupción, usá el deployment anterior si su aplicación es compatible con el esquema actual. Para restaurar datos, el TL debe verificar un backup del entorno y coordinar la recuperación. El comando de migración aplica hacia adelante.
- Anotá las dos URLs reales, el SHA, el CI de ese SHA, los cinco historiales, resultado de los logins y reserva/cancelación, y las limitaciones de la entrega. El health de la API verifica el proceso. El listado, el login y la disponibilidad verifican los datos.
- El despliegue público, presupuesto y retención efectiva siguen pendientes de confirmación en el entorno Railway. La preparación técnica se sigue en [#21](https://github.com/MarcosArielFontenla/puntomed-devlights-app/issues/21).

## Prueba local de los artefactos

Con Docker y PowerShell 7 disponibles, desde la raíz ejecutá `pwsh -NoProfile -File scripts/test-railway-demo.ps1`. El script construye ambos Dockerfiles y usa un PostgreSQL 17 descartable. Simula los metadatos y el DNS privado de Railway en una red Docker local. Usa los puertos loopback 5089 y 5189 para los dos servicios HTTP. Para el flujo de desarrollo habitual seguí el [README](../README.md).

En el ensayo se construyeron ambas imágenes, se aplicaron ocho migraciones y la reejecución terminó con cero pendientes. Un segundo comando fue rechazado mientras el bloqueo estaba tomado. El aprovisionamiento verificó los tres logins y el perfil vinculado. La segunda ejecución conservó la contraseña, la edición del contacto, la despublicación, el horario vaciado y el turno confirmado. La prueba también verificó el health, CORS, recarga de rutas y 404 para assets ausentes. Pasaron 188 pruebas de backend con PostgreSQL 17 habilitado y 104 de frontend, además de lint y compilación Release.
