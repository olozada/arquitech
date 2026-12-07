import { numero, redondear } from '../actas/formato'

export const soportePendiente = 'Pendiente'
export const soporteNotaTotal = 'NotaCreditoTotal'
export const soporteNotaParcial = 'NotaCreditoParcial'
export const soporteReemplazada = 'Reemplazada'

export const textoFiltroSinSoporte = 'Rechazadas sin soporte'

export const valorFiltroSoportePendiente = 1

const toleranciaCantidad = 0.0001
const toleranciaValor = 0.01

export type TotalesNota = {
  subtotal: number
  iva: number
  total: number
}

export type LineaNotaValidada = {
  cantidad: number
  valor: number
  cantidadFacturada: number
  valorFacturado: number
  cantidadYaAcreditada?: number
  valorYaAcreditado?: number
}

export type SolicitudNotaCredito = {
  numero: string
  fecha: string
  cufe: string | null
  origen: 1
  subtotal: number
  iva: number
  total: number
  detalles: { facturaDetalleId: number; cantidad: number; valor: number }[]
}

export type CandidataReemplazo = {
  id: number
  numero: string
  ordenCompra?: string | null
  ordenesCompraIds?: readonly number[] | null
}

export type CapturaLineaNota = {
  facturaDetalleId: number
  cantidadTexto: string
  valorTexto: string
  cantidadFacturada: number
  valorFacturado: number
  cantidadYaAcreditada?: number
  valorYaAcreditado?: number
}

export function etiquetaSoporte(soporte: string | null | undefined) {
  switch (soporte) {
    case soportePendiente:
      return 'Pendiente'
    case soporteNotaTotal:
      return 'Nota crédito total'
    case soporteNotaParcial:
      return 'Nota crédito parcial'
    case soporteReemplazada:
      return 'Reemplazada'
    default:
      return ''
  }
}

export function etiquetaEstadoFactura(
  estado: string | null | undefined,
  soporte: string | null | undefined,
  anuladaPorNota = false,
) {
  if (anuladaPorNota) {
    return 'Anulada por nota crédito'
  }

  if (estado === 'Rechazada') {
    const apoyo = etiquetaSoporte(soporte)
    return apoyo && apoyo !== 'Pendiente' ? `Rechazada · ${apoyo}` : 'Rechazada'
  }

  switch (estado) {
    case 'Conciliada':
      return 'Conciliada'
    case 'ConDiferencias':
      return 'Con diferencias'
    case 'Aprobada':
      return 'Aprobada'
    case 'PendienteCruce':
      return 'Pendiente de cruce'
    default:
      return estado?.trim() || 'Pendiente'
  }
}

export function bloqueSoporte(factura: {
  estado?: string | null
  soporteRechazo?: string | null
  administrador: boolean
}) {
  const rechazada = factura.estado === 'Rechazada'
  const soporte = factura.soporteRechazo ?? null
  const cerrado = soporte === soporteNotaTotal || soporte === soporteReemplazada
  const pendiente = soporte == null || soporte === soportePendiente
  return {
    visible: rechazada || soporte != null,
    etiqueta: etiquetaSoporte(soporte ?? (rechazada ? soportePendiente : null)),
    puedeRegistrar: factura.administrador && rechazada && !cerrado,
    puedeReemplazar: factura.administrador && rechazada && pendiente,
  }
}

export function paramsSoportePendiente(activo: boolean) {
  return activo ? { soporteRechazo: valorFiltroSoportePendiente } : {}
}

export function textoColumnaSoporte(
  soporte: string | null | undefined,
  filtroPendiente: boolean,
  anuladaPorNota = false,
) {
  if (anuladaPorNota) {
    return 'Anulada por nota crédito'
  }

  return etiquetaSoporte(soporte) || (filtroPendiente ? 'Pendiente' : '')
}

export function valorFacturadoLinea(cantidad: number, precio: number, subtotal: number) {
  if (subtotal > 0) {
    return redondear(subtotal, 2)
  }

  return redondear(cantidad * precio, 2)
}

export function acreditadoPorLinea(
  notas: readonly { detalles: readonly { facturaDetalleId: number; cantidad: number; valor: number }[] }[],
) {
  const mapa = new Map<number, { cantidad: number; valor: number }>()
  for (const nota of notas) {
    for (const detalle of nota.detalles) {
      const actual = mapa.get(detalle.facturaDetalleId) ?? { cantidad: 0, valor: 0 }
      actual.cantidad += detalle.cantidad
      actual.valor += detalle.valor
      mapa.set(detalle.facturaDetalleId, actual)
    }
  }

  return mapa
}

export function totalesNota(valores: readonly number[], documento: { subtotal: number; iva: number }): TotalesNota {
  const subtotal = redondear(valores.reduce((suma, valor) => suma + valor, 0), 2)
  const cubreSubtotal = Math.abs(subtotal - documento.subtotal) <= toleranciaValor
  let iva = 0
  if (cubreSubtotal) {
    iva = redondear(documento.iva, 2)
  } else if (documento.subtotal > 0) {
    iva = redondear((documento.iva * subtotal) / documento.subtotal, 2)
  }

  return { subtotal, iva, total: redondear(subtotal + iva, 2) }
}

export function validarLineaNota(linea: LineaNotaValidada) {
  if (linea.cantidad < 0 || linea.valor < 0) {
    return 'Cantidad y valor de la nota deben ser cero o positivos.'
  }

  const cantidadMaxima = linea.cantidadFacturada - (linea.cantidadYaAcreditada ?? 0)
  const valorMaximo = linea.valorFacturado - (linea.valorYaAcreditado ?? 0)
  if (linea.cantidad > cantidadMaxima + toleranciaCantidad) {
    return 'La nota supera la cantidad facturada en una línea.'
  }

  if (linea.valor > valorMaximo + toleranciaValor) {
    return 'La nota supera el valor facturado en una línea.'
  }

  return null
}

export function leerImporte(texto: string) {
  const limpio = texto.trim()
  if (limpio === '') {
    return 0
  }

  return numero(limpio)
}

export function armarSolicitudNota(entrada: {
  numero: string
  fecha: string
  cufe: string
  lineas: readonly CapturaLineaNota[]
  subtotalDocumento: number
  ivaDocumento: number
}): { solicitud: SolicitudNotaCredito } | { error: string } {
  const numeroNota = entrada.numero.trim()
  if (numeroNota.length === 0) {
    return { error: 'Indique el número de la nota crédito.' }
  }

  if (!entrada.fecha) {
    return { error: 'Indique la fecha de la nota crédito.' }
  }

  const detalles: SolicitudNotaCredito['detalles'] = []
  for (const linea of entrada.lineas) {
    const cantidad = leerImporte(linea.cantidadTexto)
    const valor = leerImporte(linea.valorTexto)
    if (cantidad == null || valor == null) {
      return { error: 'Cantidad y valor deben ser números.' }
    }

    const error = validarLineaNota({
      cantidad,
      valor,
      cantidadFacturada: linea.cantidadFacturada,
      valorFacturado: linea.valorFacturado,
      cantidadYaAcreditada: linea.cantidadYaAcreditada,
      valorYaAcreditado: linea.valorYaAcreditado,
    })
    if (error) {
      return { error }
    }

    if (cantidad > 0 || valor > 0) {
      detalles.push({ facturaDetalleId: linea.facturaDetalleId, cantidad, valor })
    }
  }

  if (detalles.length === 0) {
    return { error: 'Indique la cantidad o el valor a acreditar.' }
  }

  const totales = totalesNota(
    detalles.map((linea) => linea.valor),
    { subtotal: entrada.subtotalDocumento, iva: entrada.ivaDocumento },
  )
  const cufe = entrada.cufe.trim()
  return {
    solicitud: {
      numero: numeroNota,
      fecha: entrada.fecha,
      cufe: cufe.length > 0 ? cufe : null,
      origen: 1,
      subtotal: totales.subtotal,
      iva: totales.iva,
      total: totales.total,
      detalles,
    },
  }
}

export function mensajeNotaCredito(error: unknown) {
  const respuesta = (error as { response?: { status?: number; data?: { detail?: string; title?: string } } } | null)?.response
  const estado = respuesta?.status
  const detalle = respuesta?.data?.detail?.trim() || respuesta?.data?.title?.trim()
  if ((estado === 400 || estado === 409) && detalle) {
    return detalle
  }

  return null
}

export function candidatasReemplazo(
  facturaId: number,
  ordenesIds: readonly number[],
  ordenCompra: string | null | undefined,
  items: readonly CandidataReemplazo[],
) {
  const otras = items.filter((item) => item.id !== facturaId)
  if (ordenesIds.length > 0 && otras.some((item) => item.ordenesCompraIds != null)) {
    return otras.filter((item) => mismasOrdenes(item.ordenesCompraIds ?? [], ordenesIds))
  }

  const texto = ordenCompra?.trim() ?? ''
  if (texto.length > 0) {
    const porTexto = otras.filter((item) => (item.ordenCompra ?? '').trim() === texto)
    if (porTexto.length > 0) {
      return porTexto
    }
  }

  return otras
}

function mismasOrdenes(izquierda: readonly number[], derecha: readonly number[]) {
  if (izquierda.length !== derecha.length) {
    return false
  }

  const a = [...izquierda].sort((x, y) => x - y)
  const b = [...derecha].sort((x, y) => x - y)
  return a.every((valor, indice) => valor === b[indice])
}
