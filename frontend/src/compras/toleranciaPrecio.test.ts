import { describe, expect, it } from 'vitest'
import {
  ayudaToleranciaValor,
  etiquetaToleranciaValor,
  maxToleranciaValor,
  textoToleranciaAplicada,
  validarValorParametroCompras,
} from './toleranciaPrecio'

describe('tolerancia de precio por unidad', () => {
  it('valida el rango 0–100.000 del parámetro', () => {
    expect(validarValorParametroCompras('ToleranciaPrecioValor', '0')).toBeNull()
    expect(validarValorParametroCompras('ToleranciaPrecioValor', '100000')).toBeNull()
    expect(validarValorParametroCompras('ToleranciaPrecioValor', '-1')).toMatch(/entre 0/)
    expect(validarValorParametroCompras('ToleranciaPrecioValor', '100001')).toMatch(/entre 0/)
    expect(validarValorParametroCompras('ToleranciaPrecioValor', 'x')).toBe('Ingrese un número válido.')
  })

  it('muestra porcentaje y valor absoluto cuando el cruce guardó ambos', () => {
    expect(textoToleranciaAplicada({ toleranciaAplicada: 1, toleranciaAplicadaValor: 5 })).toBe(
      'Tolerancia aplicada: 1 % o $ 5,00 por unidad (el mayor)',
    )
  })

  it('en facturas antiguas sin valor absoluto muestra solo el porcentaje', () => {
    expect(textoToleranciaAplicada({ toleranciaAplicada: 0, toleranciaAplicadaValor: null })).toBe('Tolerancia aplicada: 0 %')
    expect(textoToleranciaAplicada({ toleranciaAplicada: 2.5, toleranciaAplicadaValor: undefined })).toBe('Tolerancia aplicada: 2,5 %')
  })

  it('expone la etiqueta y la ayuda del parámetro nuevo', () => {
    expect(etiquetaToleranciaValor).toBe('Tolerancia de precio por unidad ($)')
    expect(ayudaToleranciaValor).toContain('Se usa el mayor de los dos')
    expect(maxToleranciaValor).toBe(100_000)
  })
})