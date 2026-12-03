// Hook beforeReadFile: impide que el agente lea archivos con secretos.
import { readFileSync } from 'node:fs';
import { basename } from 'node:path';

const entrada = JSON.parse(readFileSync(0, 'utf8') || '{}');
const ruta = String(entrada.file_path ?? entrada.filePath ?? entrada.path ?? entrada.tool_input?.file_path ?? entrada.tool_input?.path ?? '').replaceAll('\\', '/').toLowerCase();
const nombre = basename(ruta);

const secreto =
  (nombre === '.env' || (nombre.startsWith('.env.') && nombre !== '.env.example')) ||
  nombre === 'appsettings.production.json' ||
  /(^|\/)codigo_anterior\/.*web\.config$/.test(ruta) ||
  nombre.endsWith('.pfx') || nombre.endsWith('.key') || nombre.endsWith('.jks') || nombre === 'key.properties';

const salida = secreto
  ? { permission: 'deny', user_message: `Lectura bloqueada: ${nombre} contiene secretos.`, agent_message: `No leas ${nombre}. Usa .env.example o pide el dato al usuario.` }
  : { permission: 'allow' };
process.stdout.write(JSON.stringify(salida));
