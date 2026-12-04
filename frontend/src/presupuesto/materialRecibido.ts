export const tituloColumnaMaterialRecibido = 'Material recibido (informativo)'

export const textoMaterialNoSuma =
  'No suma al costo de obra. El ejecutado sale solo de las actas aprobadas. Esto es lo recibido por compras, valorizado al precio pactado.'

export const tituloRecibidoSinItem = 'Recibido por compras sin ítem de presupuesto'

export function totalesSeguimiento(
  items: readonly { valorEjecutado: number }[],
  retirados: readonly { valorEjecutado: number }[],
  materialRecibido: number,
) {
  const suma = [...items, ...retirados].reduce((total, fila) => total + fila.valorEjecutado, 0)
  return {
    ejecutado: Math.round(suma * 100) / 100,
    materialRecibido,
  }
}

export function mostrarRecibidoSinItem(filas: readonly unknown[]) {
  return filas.length > 0
}
