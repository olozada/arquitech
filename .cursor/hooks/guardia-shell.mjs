// Hook beforeShellExecution: bloquea o pide confirmación para comandos peligrosos del agente.
// Entrada (stdin JSON): { command, cwd, ... }. Salida (stdout JSON): { permission, user_message?, agent_message? }.
import { readFileSync } from 'node:fs';

export function evaluar(comando) {
  const c = String(comando ?? '').toLowerCase();
  const baseSegura = /(_dev|_e2e|_test|_qa)\b/i.test(comando);

  const denegar = [
    [/(^|[\s"'\/\\])\.env(?!\.example)(\b|$)/, 'No se leen ni copian archivos .env: contienen credenciales.'],
    [/appsettings\.production\.json/, 'No se lee appsettings.Production.json: contiene secretos.'],
    [/git\s+push\b.*(--force\b|--force-with-lease|\s-f\b)/, 'Push forzado bloqueado.'],
    [/git\s+reset\s+--hard/, 'git reset --hard bloqueado: puede perder trabajo.'],
    [/git\s+clean\s+-[a-z]*f/, 'git clean -f bloqueado: puede borrar archivos no versionados.'],
    [/\bdrop\s+(database|table|view|schema)\b/, 'DROP bloqueado desde el agente.'],
    [/\btruncate\s+table\b/, 'TRUNCATE bloqueado desde el agente.'],
    [/(remove-item|move-item|rename-item|set-content|out-file|\brm\b|\bmv\b|\bdel\b|>\s*)[^|;&]*codigo_anterior/, 'Codigo_anterior es solo lectura.'],
  ];
  for (const [patron, mensaje] of denegar) {
    if (patron.test(c)) return { permission: 'deny', mensaje };
  }

  const confirmar = [
    [/ef\s+database\s+(update|drop)/, 'Va a modificar una base de datos.', true],
    [/--reset|--seed-demo|--seed-plantilla/, 'Va a reiniciar o sembrar datos.', true],
    [/\bsqlcmd\b|invoke-sqlcmd/, 'Va a ejecutar SQL directo. Confirme la base y que es de desarrollo.', false],
    [/npm\s+run\s+test:e2e/, 'Las pruebas E2E escriben datos. Confirme que apuntan a la base de desarrollo ARQUITECTOS en localhost.', false],
    [/remove-item\b.*-recurse|\brm\s+-[a-z]*r|rmdir\s+\/s/, 'Borrado recursivo. Confirme la ruta.', false],
    [/git\s+push\b/, 'Va a publicar cambios en el remoto.', false],
    [/dotnet\s+publish|msdeploy|inetpub/, 'Va a publicar o copiar al servidor.', false],
  ];
  for (const [patron, mensaje, permitidoEnBaseSegura] of confirmar) {
    if (patron.test(c) && !(permitidoEnBaseSegura && baseSegura)) {
      return { permission: 'ask', mensaje };
    }
  }
  return { permission: 'allow' };
}

if (process.argv[1] && import.meta.url.endsWith(process.argv[1].replaceAll('\\', '/').split('/').pop())) {
  const entrada = JSON.parse(readFileSync(0, 'utf8') || '{}');
  const comando = entrada.command ?? entrada.tool_input?.command ?? entrada.input?.command ?? '';
  const { permission, mensaje } = evaluar(comando);
  const salida = mensaje ? { permission, user_message: mensaje, agent_message: mensaje } : { permission };
  process.stdout.write(JSON.stringify(salida));
}
