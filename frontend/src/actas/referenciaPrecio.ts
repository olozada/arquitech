export type ReferenciaPrecio = {
  precioPresupuesto?: number | null
  precioMinimoLista?: number | null
  precioPromedioReciente?: number | null
  referencia?: number | null
  umbralPct: number
}

export type OrigenReferencia = 'presupuesto' | 'promedio' | 'lista'

export type ParametrosReferencia = {
  construccionId: number
  conceptoId: number
  insumoId?: number
  presupuestoItemId?: number
  unidadMedidaId?: number
}

const etiquetas: Record<OrigenReferencia, string> = {
  presupuesto: 'Presupuesto',
  promedio: 'Promedio reciente',
  lista: 'Mínimo de lista',
}

export function parametrosReferencia(linea: {
  construccionId: string
  conceptoId: string
  insumoId: string
  presupuestoItemId: string
  unidadMedidaId: string
}): ParametrosReferencia | null {
  const construccionId = Number(linea.construccionId)
  const conceptoId = Number(linea.conceptoId)
  if (!(construccionId > 0) || !(conceptoId > 0)) {
    return null
  }

  return {
    construccionId,
    conceptoId,
    insumoId: positivo(linea.insumoId),
    presupuestoItemId: positivo(linea.presupuestoItemId),
    unidadMedidaId: positivo(linea.unidadMedidaId),
  }
}

export function porcentajeSobre(precio: number, referencia: number) {
  return redondear1(((precio - referencia) / referencia) * 100)
}

const diezMil = 10n ** 4n
const unMillon = 10n ** 6n

export function superaUmbral(precio: number, referencia: number | null | undefined, umbralPct: number) {
  if (referencia == null || referencia <= 0) {
    return false
  }

  // centavos > referencia × (100 + umbral). Referencia en micro-unidades (×10^6) y umbral en diezmilésimas (×10^4).
  // ×100 en ambos lados deja la misma unidad: centavos × 10^4 × 10^6 × 100 > micro × 100 × (100 × 10^4 + umbral × 10^4).
  const centavos = Math.round(precio * 100)
  const referenciaMicro = Math.round(referencia * 1e6)
  const umbralEscalado = Math.round(umbralPct * 1e4)
  return BigInt(centavos) * diezMil * unMillon * 100n
    > BigInt(referenciaMicro) * 100n * (100n * diezMil + BigInt(umbralEscalado))
}

export function origenReferencia(referencia: Pick<ReferenciaPrecio, 'precioPresupuesto' | 'precioPromedioReciente' | 'precioMinimoLista'>): OrigenReferencia | null {
  if (referencia.precioPresupuesto != null) {
    return 'presupuesto'
  }

  if (referencia.precioPromedioReciente != null) {
    return 'promedio'
  }

  if (referencia.precioMinimoLista != null) {
    return 'lista'
  }

  return null
}

export function verOrigen(tipoUsuario: string | undefined) {
  return tipoUsuario === 'Arquitecto' || tipoUsuario === 'Revisor' || tipoUsuario === 'Administrador'
}

export function etiquetaOrigen(origen: OrigenReferencia) {
  return etiquetas[origen]
}

export function textoPorcentaje(precio: number, referencia: number) {
  return `Supera la referencia en ${porcentajeSobre(precio, referencia).toLocaleString('es-CO', { minimumFractionDigits: 1, maximumFractionDigits: 1 })} %`
}

export function justificacionValida(texto: string) {
  const largo = texto.trim().length
  return largo >= 10 && largo <= 300
}

export function mostrarJustificacion(supera: boolean, errorServidor: string | null) {
  return supera || Boolean(errorServidor)
}

export function puedeGuardarLinea(supera: boolean, texto: string) {
  return !supera || justificacionValida(texto)
}

export function debeMostrarAlerta(superaReferencia: boolean) {
  return superaReferencia
}

export function textoAlerta(justificacion: string | null | undefined) {
  const texto = justificacion?.trim()
  return texto ? texto : 'Sin justificación'
}

export function esMensajeJustificacion(texto: string) {
  return texto.toLowerCase().includes('justificación')
}

function positivo(valor: string) {
  const numero = Number(valor)
  return numero > 0 ? numero : undefined
}

function redondear1(valor: number) {
  const signo = valor < 0 ? -1 : 1
  return (signo * Math.round(Math.abs(valor) * 10)) / 10
}
