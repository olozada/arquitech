import { expect, test } from 'vitest'
import { tituloEjecutadoRetirado, totalEjecutadoVisible } from './seguimientoTotales'

test('el ejecutado visible suma los ítems vigentes y los retirados', () => {
  expect(tituloEjecutadoRetirado).toBe('Ejecutado de ítems retirados')
  expect(totalEjecutadoVisible([{ valorEjecutado: 100 }], [{ valorEjecutado: 40 }])).toBe(140)
  expect(totalEjecutadoVisible([{ valorEjecutado: 80 }], [])).toBe(80)
})
