export const tituloEjecutadoRetirado = 'Ejecutado de ítems retirados'

export function totalEjecutadoVisible(
  items: { valorEjecutado: number }[],
  retirados: { valorEjecutado: number }[],
) {
  const suma = [...items, ...retirados].reduce((total, fila) => total + fila.valorEjecutado, 0)
  return Math.round(suma * 100) / 100
}
