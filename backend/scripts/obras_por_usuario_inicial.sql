-- Asigna a cada Arquitecto y Revisor las obras donde aparecen en actas.
-- Idempotente. Se revisa y se corre en el servidor; no forma parte de la migración.
INSERT INTO UsuarioConstrucciones (UsuarioId, ConstruccionId)
SELECT DISTINCT u.Id, d.ConstruccionId
FROM Usuarios u
JOIN Actas a ON (u.TipoUsuarioId = 2 AND a.ArquitectoId = u.ArquitectoId)
             OR (u.TipoUsuarioId = 4 AND a.RevisorId = u.RevisorId)
JOIN ActaDetalles d ON d.NumeroActa = a.NumeroActa
WHERE u.Activo = 1
  AND NOT EXISTS (
      SELECT 1 FROM UsuarioConstrucciones x
      WHERE x.UsuarioId = u.Id AND x.ConstruccionId = d.ConstruccionId);
