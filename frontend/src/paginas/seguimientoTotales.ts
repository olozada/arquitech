export const tituloEjecutadoRetirado = 'Ejecutado de ítems retirados'

export type LineaSinReasignarVisible = {
  tipo: string
  codigo: string
  descripcion: string
  version: number
}

export function textoAvisoLineasSinReasignar(lineas: LineaSinReasignarVisible[]) {
  if (lineas.length === 0) {
    return null
  }

  const lista = lineas
    .map((linea) => `${linea.tipo} ${linea.codigo} ${linea.descripcion} (v${linea.version})`)
    .join('; ')
  return `${lineas.length} línea(s) siguen en una versión cerrada y no se reasignaron: ${lista}`
}

export function totalEjecutadoVisible(
  items: { valorEjecutado: number }[],
  retirados: { valorEjecutado: number }[],
) {
  const suma = [...items, ...retirados].reduce((total, fila) => total + fila.valorEjecutado, 0)
  return Math.round(suma * 100) / 100
}
