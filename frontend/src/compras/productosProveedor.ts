export const mensajeCodigoRepetido = 'Ese código ya existe para este proveedor'

const textosAccion: Record<string, string> = {
  Nuevo: 'Nuevo',
  ActualizaPrecio: 'Actualiza precio',
  SinCambio: 'Sin cambio',
  Omitido: 'Omitido',
}

export function textoAccionCargue(accion: string) {
  return textosAccion[accion] ?? accion
}

export function textoTotalResultante(total: number) {
  if (total === 1) {
    return 'Quedará 1 producto'
  }

  return `Quedarán ${total} productos`
}

export function textoResultadoCargue(resultado: {
  productosNuevos: number
  preciosActualizados: number
  unificados: number
  omitidos: number
}) {
  return `Productos nuevos: ${resultado.productosNuevos}. Precios actualizados: ${resultado.preciosActualizados}. Unificados: ${resultado.unificados}. Omitidos: ${resultado.omitidos}.`
}

export function mensajeAltaProducto(estadoHttp: number | undefined) {
  if (estadoHttp === 409) {
    return mensajeCodigoRepetido
  }

  return null
}

export function mensajeConflictoCargue(estadoHttp: number | undefined, detalle: string | undefined) {
  if (estadoHttp !== 409) {
    return null
  }

  const texto = detalle?.trim() ?? ''
  return texto.length > 0 ? texto : null
}

export function filtrarProductos<T extends { codigo: string; descripcion: string }>(productos: T[], busqueda: string) {
  const texto = busqueda.trim().toLowerCase()
  if (texto.length === 0) {
    return productos
  }

  return productos.filter((producto) =>
    producto.codigo.toLowerCase().includes(texto) || producto.descripcion.toLowerCase().includes(texto))
}
