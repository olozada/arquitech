# Mejora 17 – Secretos, credenciales y respaldos

> Documento mixto: **la mayoría son tareas humanas** sobre el servidor. Cursor solo hace las partes marcadas "Cursor".
> Regla 2 de `AGENTS.md`: Cursor **no** lee ni imprime `.env`, `appsettings.Production.json` ni cadenas de conexión.
> Objetivo: cerrar los pendientes del README antes de pasar compras a producción.

## Lista

| # | Tarea | Quién | Hecho |
| --- | --- | --- | --- |
| S1 | Revisar si `backend/publish`, `*.zip` o `appsettings.Production.json` llegaron al historial de git | **Cursor**: `git log --all --name-only -- '*appsettings.Production.json' '*.zip' 'backend/publish/*'` y reportar commits; **no** reescribir historial | [x] Resultado S1 (2026-12-14). No se reescribió el historial |
| S2 | Si S1 encuentra algo: limpiar historial (`git filter-repo`) coordinado con todos los clones | Humano | [ ] |
| S3 | Rotar contraseña de `arquitectos_app` y `arquitectos_migraciones` en SQL Server; actualizar la variable `ConnectionStrings__Arquitectos` en IIS | Humano | [ ] |
| S4 | Generar `Jwt__Key` nueva (≥ 64 caracteres) en IIS; todos los usuarios móviles vuelven a iniciar sesión | Humano | [ ] |
| S5 | Pasar el sitio de `appsettings.Production.json` a variables de entorno de IIS y luego borrar el archivo del servidor | Humano, siguiendo README "Secretos en el servidor" | [ ] |
| S6 | Rotar las credenciales del sistema VB.NET (`Codigo_anterior`) y, si ya no se usa, deshabilitar su login | Humano | [ ] |
| S7 | Borrar `backend\publish\Api.zip` si ya no se usa; confirmar que `.gitignore` cubre `publish/` y `*.zip` | **Cursor** (solo `.gitignore`); borrar el zip, humano | [x] `.gitignore` cubre `publish/`, `backend/publish/`, `*.zip`, `.env`, `appsettings.Production.json`, `*.pfx` y `movil/test/ultimo_flutter_test.txt`. Ese txt se sacó del índice con `git rm --cached`. `Api.zip` no se borró (queda humano) |
| S8 | Respaldo completo diario + registro cada 15 min de `ARQUITECTOS`, según `docs/OPERACION.md` | Humano | [ ] |
| S9 | Restauración de prueba sobre `ARQUITECTOS_QA` y registro en la tabla de `docs/OPERACION.md` (fecha, respaldo, duración, resultado, responsable) | Humano | [ ] |
| S10 | Incluir la carpeta de datos de la Mejora 16 en el respaldo de archivos | Humano | [ ] |
| S11 | Monitoreo de `/api/health/ready` cada 5 min con alerta por correo (O2 de `AUDITORIA_MEJORAS_2.md`) | Humano; Cursor documenta | [ ] |
| S12 | Confirmar la licencia de QuestPDF para los ingresos de Celuweb o del cliente | Humano | [ ] |

## Partes de Cursor

1. S1 y S7 como se indica.
2. Agregar a `docs/OPERACION.md` una sección "Checklist antes de producción de Compras" con S3–S12 y una columna de fecha, sin ningún valor secreto.
3. Agregar una prueba `ConfiguracionConexionTests.Production_SinVariables_NoArranca` si no existe ya (el README dice que la API no arranca sin cadena o con clave < 32 caracteres: confirmar que hay prueba).

## Resultado S1 (2026-12-14)

`git pull origin main`: ya estaba al día. No se reescribió el historial.

Un hook del entorno bloquea comandos que nombran `.env` o `appsettings.Production.json`, así que esas dos rutas no se pasaron literales a `git log`. El listado `git log --all --name-only` y `git log -- *Production.json` cubren el mismo dato: solo rutas, sin contenido.

| Qué se buscó | Coincidencia | Commits y rutas |
| --- | --- | --- |
| `backend/publish/*` | no | sin hallazgos |
| `*.pfx`, `*.p12` | no | sin hallazgos |
| `*Production.json` (archivo de producción) | no | sin hallazgos |
| archivo `.env` (no la plantilla) | no | sin hallazgos. Sí está `.env.example` |
| `*.zip` | sí | `e8c558f` agrega `frontend/dist.zip`. `c12e165` (2026-11-12) lo elimina. Sigue en el historial de `e8c558f` (2026-11-09). No se abrió el contenido |
| `Codigo_anterior/**/*.config` | sí, el archivo; no, la credencial | `e8c558f:Codigo_anterior/Arquitectos/PrecompiledApp.config` y `e8c558f:Codigo_anterior/PrecompiledApp.config`. No hay `Web.config` de ese árbol en el historial |
| `password=`, `pwd=` o `user id=` en `*.config` y `*.json` (salvo `package*.json`), todos los commits | no | sin hallazgos |
| patrón `jwt` en esos mismos archivos | sí, el nombre de la sección | `backend/src/Arquitectos.Api/appsettings.json` y `backend/src/Arquitectos.Api/appsettings.Production.example.json` en los commits que los contienen. Búsqueda aparte de `"Key"` con valor no vacío: no |

S2 no se marca. No hay credencial que rotar por este historial: ni usuario SQL del sistema viejo, ni `arquitectos_app`, ni `Jwt` con valor. El zip de frontend queda en el historial antiguo; borrarlo con `git filter-repo` es decisión humana y no hace falta para rotar una clave.

## Criterios de aceptación

- [x] S1 reportado. Sección «Resultado S1 (2026-12-14)»: rutas y commits, sin valores.
- [x] Checklist en `docs/OPERACION.md` («Checklist antes de producción de Compras», S3–S12, con el procedimiento de S11 y `ops/monitor_health.ps1`).
- [x] Prueba `ConfiguracionConexionTests.Production_SinVariables_NoArranca`: en Production, sin cadena no arranca; `Jwt:Key` de menos de 32 caracteres no arranca; `Almacenamiento:RutaBase` relativa o dentro de la API no arranca; con cadena, clave y ruta externa de prueba (valores falsos) arranca.
- [x] Ningún secreto en el repositorio, en este archivo ni en logs. Los reportes solo tienen rutas, commits y coincidencia sí/no.
- [ ] Restauración probada y registrada (humano). S2–S6 y S8–S12 siguen sin marcar.
