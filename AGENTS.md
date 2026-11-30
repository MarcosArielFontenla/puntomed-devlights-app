# Trabajar en PuntoMed

Leé el README, PUNTOMED_DOCUMENTACION_PROYECTO.md y el issue asignado antes de editar. PUNTOMED_SCAFFOLD.md define la Foundation. Acordá con el TL cualquier cambio de arquitectura o alcance.

- Partí de la rama principal actualizada. Usá una rama por issue, por ejemplo `feat/12-valentina-login`.
- Implementá el recorrido frontend y backend que indiquen los criterios de aceptación. Mantené los cambios y refactors dentro del issue.
- La API compone cinco módulos. Cada módulo tiene un solo proyecto con Domain, Application e Infrastructure. Los controllers manejan HTTP y delegan las reglas en el módulo.
- Cuando un issue necesite persistencia, usá EF Core con Npgsql, contexto, schema e historial de migraciones propios. Para cruzar módulos, usá IDs y contratos públicos acordados con el TL. Evitá ciclos y consultas a tablas ajenas.
- Incorporá dependencias y abstracciones cuando una funcionalidad concreta las requiera. Usá datos ficticios y guardá los secretos en user-secrets o en variables del host.
- Ejecutá las validaciones del README y probá el recorrido afectado. Vinculá el PR al issue con `Closes #N` y adjuntá comandos, resultados y capturas cuando correspondan.
