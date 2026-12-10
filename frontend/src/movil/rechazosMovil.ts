import { dinero } from '../actas/formato'

export const rutaSincronizacionMovil = '/admin/sincronizacion-movil'

export const tituloKpiRechazosMovil = 'Rechazos del celular sin atender'

export const codigoKpiRechazosMovil = 'K13'

export const notaAtencionMin = 10

export const notaAtencionMax = 300

export const tiposOperacionMovil = [
  'AgregarLinea',
  'EditarLinea',
  'EliminarLinea',
  'RevisarLinea',
  'RegistrarRecepcion',
] as const

export type TipoOperacionMovil = (typeof tiposOperacionMovil)[number]

export type ContenidoOperacionRechazada = {
  descripcion?: string | null
  cantidad?: number | null
  precio?: number | null
  justificacionPrecio?: string | null
  presupuestoItemId?: number | null
  noPresupuestado?: boolean | null
  motivoNoPresupuestado?: string | null
  lineasRecepcion?: {
    insumoId: number
    insumoNombre?: string | null
    cantidadConforme: number
    cantidadRechazada: number
    observacion?: string | null
  }[] | null
  itemPresupuestoDescripcion?: string | null
}

export type FiltroRechazosMovil = {
  desde: string
  hasta: string
  usuarioId: number
  tipo: string
  verAtendidas: boolean
  pagina: number
}

export function paramsOperacionesRechazadas(filtro: FiltroRechazosMovil, tamano = 25) {
  return {
    desde: filtro.desde || undefined,
    hasta: filtro.hasta || undefined,
    usuarioId: filtro.usuarioId > 0 ? filtro.usuarioId : undefined,
    tipo: filtro.tipo || undefined,
    atendidas: filtro.verAtendidas ? true : false,
    pagina: filtro.pagina,
    tamano,
  }
}

export function etiquetaTipoOperacion(tipo: string) {
  switch (tipo) {
    case 'AgregarLinea':
      return 'Agregar línea al acta'
    case 'EditarLinea':
      return 'Editar línea del acta'
    case 'EliminarLinea':
      return 'Eliminar línea del acta'
    case 'RevisarLinea':
      return 'Revisar línea del acta'
    case 'RegistrarRecepcion':
      return 'Registrar recepción'
    default:
      return tipo
  }
}

export function etiquetaEstadoOperacion(estado: string) {
  if (estado === 'Conflicto') {
    return 'Conflicto'
  }

  return 'Rechazada'
}

export function textoAtencion(atendidaEn: string | null | undefined) {
  return atendidaEn ? 'Atendida' : 'Sin atender'
}

export function validarNotaAtencion(texto: string) {
  const nota = texto.trim()
  if (nota.length < notaAtencionMin) {
    return `La nota debe tener al menos ${notaAtencionMin} caracteres.`
  }

  if (nota.length > notaAtencionMax) {
    return `La nota no puede superar ${notaAtencionMax} caracteres.`
  }

  return null
}

export function fechaHoraIso(valor: string) {
  const fecha = new Date(valor)
  if (Number.isNaN(fecha.getTime())) {
    return valor
  }

  return new Intl.DateTimeFormat('es-CO', {
    dateStyle: 'short',
    timeStyle: 'short',
  }).format(fecha)
}

export function rutaActa(numero: number | null | undefined) {
  return numero ? `/actas/${numero}` : null
}

export function rutaOrdenCompra(ordenCompraId: number | null | undefined) {
  return ordenCompraId ? `/compras/ordenes/${ordenCompraId}` : null
}

export function referenciaOrigen(fila: {
  tipo: string
  numeroActa?: number | null
  ordenCompraId?: number | null
}) {
  if (fila.tipo === 'RegistrarRecepcion' && fila.ordenCompraId) {
    return { etiqueta: `OC ${fila.ordenCompraId}`, ruta: rutaOrdenCompra(fila.ordenCompraId) }
  }

  if (fila.numeroActa) {
    return { etiqueta: `Acta ${fila.numeroActa}`, ruta: rutaActa(fila.numeroActa) }
  }

  if (fila.ordenCompraId) {
    return { etiqueta: `OC ${fila.ordenCompraId}`, ruta: rutaOrdenCompra(fila.ordenCompraId) }
  }

  return { etiqueta: '—', ruta: null }
}

export function lineasContenidoOperacion(operacion: {
  tipo: string
  perfil: string
  contenido: ContenidoOperacionRechazada
}) {
  const { contenido, tipo, perfil } = operacion
  if (tipo === 'RegistrarRecepcion' && contenido.lineasRecepcion?.length) {
    return contenido.lineasRecepcion.map((linea) => {
      const nombre = linea.insumoNombre?.trim()
      const rotulo = nombre ? nombre : `Insumo ${linea.insumoId}`
      const texto = `${rotulo}: conforme ${linea.cantidadConforme}, rechazado ${linea.cantidadRechazada}`
      return linea.observacion?.trim() ? `${texto} (${linea.observacion.trim()})` : texto
    })
  }

  const lineas: string[] = []
  if (contenido.descripcion?.trim()) {
    lineas.push(`Descripción: ${contenido.descripcion.trim()}`)
  }

  if (contenido.cantidad != null) {
    lineas.push(`Cantidad: ${contenido.cantidad}`)
  }

  if (contenido.precio != null && !esPerfilSinPrecios(perfil)) {
    lineas.push(`Precio: ${dinero(contenido.precio, 2)}`)
  }

  if (contenido.justificacionPrecio?.trim()) {
    lineas.push(`Justificación de precio: ${contenido.justificacionPrecio.trim()}`)
  }

  if (contenido.presupuestoItemId) {
    const descripcion = contenido.itemPresupuestoDescripcion?.trim()
    lineas.push(
      descripcion
        ? `Ítem de presupuesto: ${descripcion}`
        : `Ítem de presupuesto: ${contenido.presupuestoItemId}`,
    )
  }

  if (contenido.noPresupuestado) {
    lineas.push('Línea no presupuestada')
    if (contenido.motivoNoPresupuestado?.trim()) {
      lineas.push(`Motivo: ${contenido.motivoNoPresupuestado.trim()}`)
    }
  }

  return lineas.length > 0 ? lineas : ['Sin detalle de la operación.']
}

export function esPerfilSinPrecios(perfil: string) {
  return perfil.toLocaleLowerCase('es').includes('almacen')
}

export function contenidoMuestraPrecio(operacion: {
  tipo: string
  perfil: string
  contenido: ContenidoOperacionRechazada
}) {
  return lineasContenidoOperacion(operacion).some((linea) => linea.startsWith('Precio:'))
}