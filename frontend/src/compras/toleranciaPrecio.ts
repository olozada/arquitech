import { dinero } from '../actas/formato'
import { claveUmbral, etiquetaUmbral } from './aprobacionFactura'

export const claveToleranciaPct = 'ToleranciaPrecioLinea'

export const claveToleranciaValor = 'ToleranciaPrecioValor'

export const etiquetaToleranciaPct = 'Tolerancia de precio por línea (%)'

export const etiquetaToleranciaValor = 'Tolerancia de precio por unidad ($)'

export const ayudaToleranciaValor =
  'Diferencia de precio por unidad que se acepta sin revisión, además del porcentaje. Se usa el mayor de los dos.'

export const minToleranciaValor = 0

export const maxToleranciaValor = 100_000

const prioridadParametros = [
  claveToleranciaPct,
  claveToleranciaValor,
  claveUmbral,
  'ToleranciaRedondeo',
] as const

export function ordenarParametrosCompras<T extends { clave: string }>(filas: readonly T[]) {
  const prioridad = new Map(prioridadParametros.map((clave, indice) => [clave, indice]))
  return [...filas].sort((a, b) => {
    const ordenA = prioridad.get(a.clave as (typeof prioridadParametros)[number]) ?? 100
    const ordenB = prioridad.get(b.clave as (typeof prioridadParametros)[number]) ?? 100
    if (ordenA !== ordenB) {
      return ordenA - ordenB
    }

    return a.clave.localeCompare(b.clave, 'es')
  })
}

export function etiquetaParametroCompras(clave: string) {
  if (clave === claveToleranciaPct) {
    return etiquetaToleranciaPct
  }

  if (clave === claveToleranciaValor) {
    return etiquetaToleranciaValor
  }

  if (clave === claveUmbral) {
    return etiquetaUmbral
  }

  if (clave === 'ToleranciaRedondeo') {
    return 'Tolerancia de redondeo en totales ($)'
  }

  return clave
}

export function ayudaParametroCompras(clave: string) {
  return clave === claveToleranciaValor ? ayudaToleranciaValor : null
}

export function validarValorParametroCompras(clave: string, texto: string) {
  const valor = Number(texto)
  if (!Number.isFinite(valor)) {
    return 'Ingrese un número válido.'
  }

  if (clave === claveToleranciaValor && (valor < minToleranciaValor || valor > maxToleranciaValor)) {
    return `El valor debe estar entre ${minToleranciaValor} y ${maxToleranciaValor.toLocaleString('es-CO')}.`
  }

  return null
}

export type ToleranciasFactura = {
  toleranciaAplicada?: number | null
  toleranciaAplicadaValor?: number | null
}

export function textoToleranciaAplicada(factura: ToleranciasFactura) {
  const porcentaje = factura.toleranciaAplicada
  if (porcentaje == null) {
    return null
  }

  const porcentajeTexto = formatearPorcentaje(porcentaje)
  if (factura.toleranciaAplicadaValor == null) {
    return `Tolerancia aplicada: ${porcentajeTexto} %`
  }

  return `Tolerancia aplicada: ${porcentajeTexto} % o ${dinero(factura.toleranciaAplicadaValor, 2)} por unidad (el mayor)`
}

function formatearPorcentaje(valor: number) {
  return new Intl.NumberFormat('es-CO', { maximumFractionDigits: 4 }).format(valor)
}