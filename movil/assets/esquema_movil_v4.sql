CREATE TABLE meta (clave TEXT PRIMARY KEY, valor TEXT NOT NULL);
-- claves: version_esquema, generado_en, usuario_id, tipo_usuario_id, meses_historial, version_api

CREATE TABLE usuario (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL, tipo_usuario_id INTEGER NOT NULL,
  arquitecto_id INTEGER, contratista_id INTEGER, revisor_id INTEGER);

CREATE TABLE tipos_usuario (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE arquitectos  (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE revisores    (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE contratistas (id INTEGER PRIMARY KEY, nombre TEXT NOT NULL);
CREATE TABLE construcciones (id INTEGER PRIMARY KEY, descripcion TEXT NOT NULL);
CREATE TABLE conceptos (id INTEGER PRIMARY KEY, codigo TEXT, descripcion TEXT NOT NULL, unidad TEXT);
CREATE TABLE unidades_medida (id INTEGER PRIMARY KEY, descripcion TEXT NOT NULL);
CREATE TABLE insumos (id INTEGER PRIMARY KEY, codigo TEXT, descripcion TEXT NOT NULL, unidad TEXT);

-- Ítems del presupuesto aprobado (no plantilla) de las obras de construcciones, sin precio
CREATE TABLE items_presupuesto_acta (id INTEGER PRIMARY KEY, construccion_id INTEGER NOT NULL,
  codigo TEXT, descripcion TEXT NOT NULL, unidad TEXT, concepto_id INTEGER, unidad_medida_id INTEGER, precio TEXT);
CREATE INDEX ix_ipa_construccion ON items_presupuesto_acta(construccion_id);

-- Obras de construcciones con presupuesto aprobado y no plantilla, aunque no tengan ítems
CREATE TABLE obras_con_presupuesto (construccion_id INTEGER PRIMARY KEY);

CREATE TABLE actas (numero_acta INTEGER PRIMARY KEY, fecha_inicial TEXT NOT NULL, fecha_final TEXT NOT NULL,
  arquitecto_id INTEGER NOT NULL, revisor_id INTEGER NOT NULL, contratista_id INTEGER NOT NULL,
  observacion TEXT, etapa INTEGER NOT NULL, cerrada INTEGER NOT NULL, fecha_registro TEXT NOT NULL, row_version TEXT NOT NULL);

CREATE TABLE acta_detalles (
  local_id TEXT PRIMARY KEY,            -- id_cliente si existe; si no, 's' || id
  id INTEGER UNIQUE,                    -- id del servidor (NULL en líneas creadas offline)
  id_cliente TEXT,
  numero_acta INTEGER NOT NULL REFERENCES actas(numero_acta),
  construccion_id INTEGER NOT NULL, concepto_id INTEGER NOT NULL,
  unidad_medida_id INTEGER, insumo_id INTEGER, presupuesto_item_id INTEGER,
  cantidad TEXT NOT NULL, precio TEXT NOT NULL, subtotal TEXT NOT NULL,
  descripcion TEXT NOT NULL, tipo_usuario_id INTEGER NOT NULL, aprobado INTEGER NULL,
  justificacion_precio TEXT,
  no_presupuestado INTEGER NOT NULL DEFAULT 0,
  motivo_no_presupuestado TEXT,
  row_version TEXT,
  estado_local TEXT NOT NULL DEFAULT 'sincronizado'  -- sincronizado | nuevo | modificado | eliminado
);
CREATE INDEX ix_detalles_acta ON acta_detalles(numero_acta);

CREATE TABLE referencias_precio (
  construccion_id INTEGER NOT NULL,
  concepto_id INTEGER NOT NULL,
  insumo_id INTEGER,
  presupuesto_item_id INTEGER,
  referencia TEXT NOT NULL,
  umbral_pct TEXT NOT NULL
);
CREATE INDEX ix_referencias_precio ON referencias_precio(construccion_id, concepto_id);

-- Solo para Arquitecto: mismo resultado que la web (ListarAsync/ObtenerAsync/ValidacionAsync/SeguimientoAsync)
CREATE TABLE presupuestos (id INTEGER PRIMARY KEY, construccion_id INTEGER NOT NULL, construccion TEXT NOT NULL,
  nombre TEXT NOT NULL, version INTEGER, estado TEXT NOT NULL, total TEXT, actualizado_en TEXT,
  detalle_json TEXT NOT NULL, validacion_json TEXT, seguimiento_json TEXT);

-- Cola local (vacía al generar). entidad: acta | recepcion
CREATE TABLE outbox (id_operacion TEXT PRIMARY KEY, secuencia INTEGER NOT NULL UNIQUE, tipo TEXT NOT NULL,
  entidad TEXT NOT NULL DEFAULT 'acta',
  numero_acta INTEGER, local_id TEXT, payload_json TEXT NOT NULL, creada_en TEXT NOT NULL,
  estado TEXT NOT NULL DEFAULT 'pendiente', intentos INTEGER NOT NULL DEFAULT 0, resultado_json TEXT);

-- Compras (con filas solo para el Almacenista)
CREATE TABLE ordenes_compra (id INTEGER PRIMARY KEY, numero INTEGER NOT NULL, numero_texto TEXT NOT NULL,
  proveedor TEXT NOT NULL, construccion_id INTEGER NOT NULL, fecha TEXT NOT NULL, fecha_entrega TEXT,
  lugar_entrega TEXT, observacion TEXT, estado INTEGER NOT NULL);
CREATE INDEX ix_oc_construccion ON ordenes_compra(construccion_id);

CREATE TABLE orden_compra_detalles (id INTEGER PRIMARY KEY, orden_compra_id INTEGER NOT NULL REFERENCES ordenes_compra(id),
  insumo_id INTEGER NOT NULL, descripcion TEXT NOT NULL, unidad TEXT,
  cantidad TEXT NOT NULL,
  recibido_conforme TEXT NOT NULL,
  recibido_local TEXT NOT NULL DEFAULT '0');
CREATE INDEX ix_ocd_orden ON orden_compra_detalles(orden_compra_id);

CREATE TABLE recepciones (local_id TEXT PRIMARY KEY,
  id INTEGER UNIQUE,
  orden_compra_id INTEGER NOT NULL, tipo_soporte INTEGER NOT NULL, numero_soporte TEXT NOT NULL,
  fecha_soporte TEXT NOT NULL, observacion TEXT, fecha_registro TEXT NOT NULL,
  tiene_adjunto INTEGER NOT NULL DEFAULT 0,
  estado_local TEXT NOT NULL DEFAULT 'sincronizado');
CREATE INDEX ix_rec_orden ON recepciones(orden_compra_id);

CREATE TABLE recepcion_detalles (recepcion_local_id TEXT NOT NULL REFERENCES recepciones(local_id),
  orden_compra_detalle_id INTEGER, insumo_id INTEGER NOT NULL, descripcion TEXT NOT NULL,
  cantidad_conforme TEXT NOT NULL, cantidad_rechazada TEXT NOT NULL, motivo_rechazo INTEGER NOT NULL,
  observacion TEXT);
