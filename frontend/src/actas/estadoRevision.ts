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

export function reabreRevision(
  anterior: {
    aprobado: EstadoRevision
    construccionId: number
    conceptoId: number
    unidadMedidaId: number | null
    insumoId: number | null
    presupuestoItemId: number | null
    cantidad: number
    precio: number
  },
  siguiente: {
    construccionId: number
    conceptoId: number
    unidadMedidaId: number | null
    insumoId: number | null
    presupuestoItemId: number | null
    cantidad: number
    precio: number
  },
) {
  if (anterior.aprobado == null) {
    return false
  }

  return (
    anterior.construccionId !== siguiente.construccionId ||
    anterior.conceptoId !== siguiente.conceptoId ||
    anterior.unidadMedidaId !== siguiente.unidadMedidaId ||
    anterior.insumoId !== siguiente.insumoId ||
    anterior.presupuestoItemId !== siguiente.presupuestoItemId ||
    anterior.cantidad !== siguiente.cantidad ||
    anterior.precio !== siguiente.precio
  )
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
