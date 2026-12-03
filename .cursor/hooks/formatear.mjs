// Hook afterFileEdit: formatea el archivo que el agente acaba de editar.
// Dart con `dart format`; C# con `dotnet format whitespace` sobre ese archivo. Silencioso si la herramienta no está.
import { readFileSync, existsSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { dirname, join, relative } from 'node:path';

const entrada = JSON.parse(readFileSync(0, 'utf8') || '{}');
const archivo = String(entrada.file_path ?? entrada.filePath ?? entrada.path ?? entrada.tool_input?.file_path ?? entrada.tool_input?.path ?? '');
if (!archivo || !existsSync(archivo)) process.exit(0);

const ejecutar = (cmd, args, cwd) => spawnSync(cmd, args, { cwd, stdio: 'ignore', shell: process.platform === 'win32', timeout: 25000 });

if (archivo.endsWith('.dart') && !archivo.includes('.dart_tool')) {
  ejecutar('dart', ['format', archivo]);
} else if (archivo.endsWith('.cs') && !/[\\/]Migrations[\\/]/.test(archivo)) {
  let dir = dirname(archivo);
  while (dir !== dirname(dir) && !existsSync(join(dir, 'Arquitectos.sln'))) dir = dirname(dir);
  if (existsSync(join(dir, 'Arquitectos.sln'))) {
    ejecutar('dotnet', ['format', 'whitespace', 'Arquitectos.sln', '--include', relative(dir, archivo)], dir);
  }
}
process.exit(0);
