export const opcionA10 = 'A10 Posible doble cobro de material'

export function rutaObra(construccionId: number, base = import.meta.env.BASE_URL) {
  const prefijo = base.endsWith('/') ? base.slice(0, -1) : base
  return `${prefijo}/?construccionId=${construccionId}`
}
