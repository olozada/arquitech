import { describe, expect, it } from 'vitest'
import { columnasRecepcion, exigeMotivoPrecio, textoCruce } from './reglas'

describe('orden de compra', () => {
  it('exige motivo cuando el precio pactado difiere de la lista', () => {
    expect(exigeMotivoPrecio(100, 90, '')).toBe(false)
    expect(exigeMotivoPrecio(100, 90, 'Descuento')).toBe(true)
    expect(exigeMotivoPrecio(null, 90, '')).toBe(false)
    expect(exigeMotivoPrecio(100, 100, '')).toBe(true)
  })
})

describe('recepción', () => {
  it('oculta las columnas de precio', () => {
    expect(columnasRecepcion(false).join(' ')).not.toMatch(/precio|subtotal/i)
    expect(columnasRecepcion(true)).toContain('Precio pactado')
  })
})

describe('cruce de factura', () => {
  it('traduce el resultado de la línea', () => {
    expect(textoCruce('Ok')).toBe('Coincide')
    expect(textoCruce('DiferenciaPrecio')).toBe('Diferencia de precio')
    expect(textoCruce('FacturadoSinRecibir')).toBe('Facturado sin recibir')
  })
})
