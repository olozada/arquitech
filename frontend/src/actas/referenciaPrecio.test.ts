import { describe, expect, it } from 'vitest'
import {
  debeMostrarAlerta,
  etiquetaOrigen,
  esMensajeJustificacion,
  justificacionValida,
  mostrarJustificacion,
  origenReferencia,
  porcentajeSobre,
  puedeGuardarLinea,
  superaUmbral,
  textoAlerta,
  verOrigen,
} from './referenciaPrecio'

const completa = {
  precioPresupuesto: 140,
  precioPromedioReciente: 100,
  precioMinimoLista: 50,
  referencia: 140,
  umbralPct: 10,
}

describe('referencia de precio', () => {
  it('calcula el porcentaje a un decimal y el umbral', () => {
    expect(porcentajeSobre(130, 100)).toBe(30)
    expect(porcentajeSobre(115, 100)).toBe(15)
    expect(superaUmbral(115, 100, 15)).toBe(false)
    expect(superaUmbral(130, 100, 15)).toBe(true)
    expect(superaUmbral(200, null, 15)).toBe(false)
    expect(superaUmbral(200, undefined, 15)).toBe(false)
  })

  it('supera un tope con tres decimales sin redondearlo', () => {
    expect(superaUmbral(1100.37, 1000.333, 10)).toBe(true)
    expect(superaUmbral(1100.36, 1000.333, 10)).toBe(false)
  })

  it('un precio igual al tope no supera y un centavo arriba sí', () => {
    expect(superaUmbral(1100.11, 1000.1, 10)).toBe(false)
    expect(superaUmbral(1100, 1000, 10)).toBe(false)
    expect(superaUmbral(110.0, 100, 10)).toBe(false)
    expect(superaUmbral(1100.12, 1000.1, 10)).toBe(true)
  })

  it('respeta un umbral con decimales', () => {
    expect(superaUmbral(105.26, 100, 5.25)).toBe(true)
    expect(superaUmbral(105.25, 100, 5.25)).toBe(false)
  })

  it('el precio igual al tope redondeado hacia abajo no supera', () => {
    const umbrales = [0, 5, 10, 12.5]
    for (let centavos = 1; centavos <= 1_000_000; centavos++) {
      const referencia = centavos / 100
      for (const umbral of umbrales) {
        const precio = topeHaciaAbajo(centavos, umbral)
        if (superaUmbral(precio, referencia, umbral)) {
          expect.fail(`referencia ${referencia}, umbral ${umbral}, precio ${precio}`)
        }
      }
    }
  })

  it('elige el origen por el primer campo no nulo', () => {
    expect(origenReferencia(completa)).toBe('presupuesto')
    expect(origenReferencia({ ...completa, precioPresupuesto: null })).toBe('promedio')
    expect(origenReferencia({ precioPresupuesto: null, precioPromedioReciente: null, precioMinimoLista: 50 })).toBe('lista')
    expect(origenReferencia({ precioPresupuesto: null, precioPromedioReciente: null, precioMinimoLista: null })).toBeNull()
    expect(etiquetaOrigen('presupuesto')).toBe('Presupuesto')
    expect(etiquetaOrigen('promedio')).toBe('Promedio reciente')
    expect(etiquetaOrigen('lista')).toBe('Mínimo de lista')
  })

  it('el contratista no ve el origen', () => {
    expect(verOrigen('Contratista')).toBe(false)
    expect(verOrigen('Arquitecto')).toBe(true)
    expect(verOrigen('Revisor')).toBe(true)
    expect(verOrigen('Administrador')).toBe(true)
  })

  it('la justificación es obligatoria solo sobre el umbral', () => {
    expect(mostrarJustificacion(false, null)).toBe(false)
    expect(mostrarJustificacion(true, null)).toBe(true)
    expect(justificacionValida('corto')).toBe(false)
    expect(justificacionValida('Subió el flete')).toBe(true)
    expect(justificacionValida('x'.repeat(301))).toBe(false)
    expect(puedeGuardarLinea(false, '')).toBe(true)
    expect(puedeGuardarLinea(true, 'corto')).toBe(false)
    expect(puedeGuardarLinea(true, 'Subió el flete')).toBe(true)
    expect(mostrarJustificacion(false, 'El precio supera la referencia en 30,0 %. Indique la justificación.')).toBe(true)
    expect(esMensajeJustificacion('El precio supera la referencia en 30,0 %. Indique la justificación.')).toBe(true)
  })

  it('la tabla marca solo las líneas que superan la referencia', () => {
    expect(debeMostrarAlerta(true)).toBe(true)
    expect(debeMostrarAlerta(false)).toBe(false)
    expect(textoAlerta('El proveedor cambió el precio')).toBe('El proveedor cambió el precio')
    expect(textoAlerta('  ')).toBe('Sin justificación')
    expect(textoAlerta(null)).toBe('Sin justificación')
  })
})

function topeHaciaAbajo(referenciaCentavos: number, umbralPct: number) {
  const umbralDecimas = Math.round(umbralPct * 10)
  return Math.floor((referenciaCentavos * (1000 + umbralDecimas)) / 1000) / 100
}
