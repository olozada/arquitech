// Verifica que el esquema del paquete móvil esté alineado entre servidor y app.
// Uso (desde la raíz del repo): node .cursor/skills/cambio-contrato-movil/scripts/verificar-contrato-movil.mjs
import { readFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';

const raiz = process.cwd();
const dirServidor = join(raiz, 'backend/src/Arquitectos.Infrastructure/Movil');
const dirApp = join(raiz, 'movil/assets');
const errores = [];
const avisos = [];

const versiones = (dir) =>
  existsSync(dir)
    ? readdirSync(dir).filter((f) => /^esquema_movil_v\d+\.sql$/.test(f)).map((f) => Number(f.match(/v(\d+)/)[1])).sort((a, b) => a - b)
    : [];

const vServidor = versiones(dirServidor);
const vApp = versiones(dirApp);

if (vServidor.length !== 1) errores.push(`El servidor debe tener un solo esquema_movil_vN.sql; tiene: ${vServidor.join(', ') || 'ninguno'}.`);
if (vApp.length !== 1) errores.push(`La app debe tener un solo esquema_movil_vN.sql; tiene: ${vApp.join(', ') || 'ninguno'}.`);

const n = vServidor.at(-1);
if (n !== undefined && vApp.at(-1) !== n) errores.push(`Versión distinta: servidor v${n}, app v${vApp.at(-1)}.`);

if (n !== undefined && vApp.at(-1) === n) {
  const normalizar = (t) => t.replace(/\r\n/g, '\n').trimEnd();
  const a = normalizar(readFileSync(join(dirServidor, `esquema_movil_v${n}.sql`), 'utf8'));
  const b = normalizar(readFileSync(join(dirApp, `esquema_movil_v${n}.sql`), 'utf8'));
  if (a !== b) errores.push(`esquema_movil_v${n}.sql difiere entre servidor y app.`);

  const comprasSinPrecio = ['ordenes_compra', 'orden_compra_detalles', 'recepciones', 'recepcion_detalles'];
  for (const tabla of comprasSinPrecio) {
    const m = a.match(new RegExp(`CREATE TABLE\\s+${tabla}\\s*\\(([\\s\\S]*?)\\);`, 'i'));
    if (m && /\b(precio|subtotal|total|valor)\w*/i.test(m[1])) errores.push(`La tabla ${tabla} del paquete tiene una columna de precio.`);
  }

  const buscarEn = (ruta, patron) => (existsSync(ruta) ? readFileSync(ruta, 'utf8').match(patron)?.[1] : undefined);
  const recurso = buscarEn(join(dirServidor, 'EsquemaPaqueteMovil.cs'), /esquema_movil_v(\d+)\.sql/);
  if (recurso && Number(recurso) !== n) errores.push(`EsquemaPaqueteMovil.cs apunta a v${recurso}, el archivo es v${n}.`);
  const pubspec = join(raiz, 'movil/pubspec.yaml');
  const assetPubspec = buscarEn(pubspec, /assets\/esquema_movil_v(\d+)\.sql/);
  if (assetPubspec && Number(assetPubspec) !== n) errores.push(`pubspec.yaml declara esquema v${assetPubspec}, el archivo es v${n}.`);
  if (!existsSync(join(raiz, `contratos/movil/v${n}`))) avisos.push(`No existe contratos/movil/v${n}/ (ver docs/CONTRATOS.md §C2).`);

  const versionApp = buscarEn(pubspec, /^version:\s*([\d.]+)/m);
  const appsettings = join(raiz, 'backend/src/Arquitectos.Api/appsettings.json');
  const minima = existsSync(appsettings) ? JSON.stringify(JSON.parse(readFileSync(appsettings, 'utf8')).Movil ?? {}) : '{}';
  console.log(`Esquema del paquete: v${n}`);
  console.log(`Versión de la app (pubspec): ${versionApp ?? 'no encontrada'}`);
  console.log(`Configuración Movil (appsettings.json): ${minima}`);
}

for (const a of avisos) console.log(`AVISO: ${a}`);
if (errores.length) {
  for (const e of errores) console.error(`ERROR: ${e}`);
  process.exit(1);
}
console.log('Contrato móvil alineado.');
