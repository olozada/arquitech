import { expect, test } from 'vitest'
import { textoAvisoLineasSinReasignar, tituloEjecutadoRetirado, totalEjecutadoVisible } from './seguimientoTotales'

test('el ejecutado visible suma los ítems vigentes y los retirados', () => {
  expect(tituloEjecutadoRetirado).toBe('Ejecutado de ítems retirados')
  expect(totalEjecutadoVisible([{ valorEjecutado: 100 }], [{ valorEjecutado: 40 }])).toBe(140)
  expect(totalEjecutadoVisible([{ valorEjecutado: 80 }], [])).toBe(80)
})

test('el aviso lista las líneas que siguen en una versión cerrada', () => {
  expect(textoAvisoLineasSinReasignar([])).toBeNull()
  expect(
    textoAvisoLineasSinReasignar([
      { tipo: 'Acta', codigo: '1.01', descripcion: 'Muro', version: 1 },
      { tipo: 'OrdenCompra', codigo: '1.02', descripcion: 'Cemento', version: 1 },
    ]),
  ).toBe('2 línea(s) siguen en una versión cerrada y no se reasignaron: Acta 1.01 Muro (v1); OrdenCompra 1.02 Cemento (v1)')
})
