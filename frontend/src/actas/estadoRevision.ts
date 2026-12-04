export type EstadoRevision = boolean | null | undefined

export function textoRevision(aprobado: EstadoRevision) {
  if (aprobado === true) {
    return 'Aprobada'
  }

  if (aprobado === false) {
    return 'Rechazada'
  }

  return 'Pendiente'
}

export function totalesRevision(lineas: { cantidad: number; precio: number; aprobado: EstadoRevision }[]) {
  return lineas.reduce(
    (totales, linea) => {
      const subtotal = linea.cantidad * linea.precio
      if (linea.aprobado === true) {
        totales.aprobado += subtotal
      } else if (linea.aprobado == null) {
        totales.pendiente += subtotal
      }

      return totales
    },
    { aprobado: 0, pendiente: 0 },
  )
}
