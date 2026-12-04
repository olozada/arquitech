# Mejora 17 – Secretos, credenciales y respaldos

> Documento mixto: **la mayoría son tareas humanas** sobre el servidor. Cursor solo hace las partes marcadas "Cursor".
> Regla 2 de `AGENTS.md`: Cursor **no** lee ni imprime `.env`, `appsettings.Production.json` ni cadenas de conexión.
> Objetivo: cerrar los pendientes del README antes de pasar compras a producción.

## Lista

| # | Tarea | Quién | Hecho |
| --- | --- | --- | --- |
| S1 | Revisar si `backend/publish`, `*.zip` o `appsettings.Production.json` llegaron al historial de git | **Cursor**: `git log --all --name-only -- '*appsettings.Production.json' '*.zip' 'backend/publish/*'` y reportar commits; **no** reescribir historial | [ ] |
| S2 | Si S1 encuentra algo: limpiar historial (`git filter-repo`) coordinado con todos los clones | Humano | [ ] |
| S3 | Rotar contraseña de `arquitectos_app` y `arquitectos_migraciones` en SQL Server; actualizar la variable `ConnectionStrings__Arquitectos` en IIS | Humano | [ ] |
| S4 | Generar `Jwt__Key` nueva (≥ 64 caracteres) en IIS; todos los usuarios móviles vuelven a iniciar sesión | Humano | [ ] |
| S5 | Pasar el sitio de `appsettings.Production.json` a variables de entorno de IIS y luego borrar el archivo del servidor | Humano, siguiendo README "Secretos en el servidor" | [ ] |
| S6 | Rotar las credenciales del sistema VB.NET (`Codigo_anterior`) y, si ya no se usa, deshabilitar su login | Humano | [ ] |
| S7 | Borrar `backend\publish\Api.zip` si ya no se usa; confirmar que `.gitignore` cubre `publish/` y `*.zip` | **Cursor** (solo `.gitignore`); borrar el zip, humano | [ ] |
| S8 | Respaldo completo diario + registro cada 15 min de `ARQUITECTOS`, según `docs/OPERACION.md` | Humano | [ ] |
| S9 | Restauración de prueba sobre `ARQUITECTOS_QA` y registro en la tabla de `docs/OPERACION.md` (fecha, respaldo, duración, resultado, responsable) | Humano | [ ] |
| S10 | Incluir la carpeta de datos de la Mejora 16 en el respaldo de archivos | Humano | [ ] |
| S11 | Monitoreo de `/api/health/ready` cada 5 min con alerta por correo (O2 de `AUDITORIA_MEJORAS_2.md`) | Humano; Cursor documenta | [ ] |
| S12 | Confirmar la licencia de QuestPDF para los ingresos de Celuweb o del cliente | Humano | [ ] |

## Partes de Cursor

1. S1 y S7 como se indica.
2. Agregar a `docs/OPERACION.md` una sección "Checklist antes de producción de Compras" con S3–S12 y una columna de fecha, sin ningún valor secreto.
3. Agregar una prueba `ConfiguracionConexionTests.Production_SinVariables_NoArranca` si no existe ya (el README dice que la API no arranca sin cadena o con clave < 32 caracteres: confirmar que hay prueba).

## Criterios de aceptación

- [ ] S1 reportado.
- [ ] Checklist en `docs/OPERACION.md`.
- [ ] Ningún secreto en el repositorio, en este archivo ni en logs.
- [ ] Restauración probada y registrada (humano).
