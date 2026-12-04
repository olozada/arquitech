import { describe, expect, it } from 'vitest'
import { reabreRevision, textoRevision, totalesRevision } from './estadoRevision'

describe('revisión de la línea', () => {
  it('muestra el badge y separa el total aprobado del pendiente', () => {
    expect(textoRevision(null)).toBe('Pendiente')
    expect(textoRevision(undefined)).toBe('Pendiente')
    expect(textoRevision(true)).toBe('Aprobada')
    expect(textoRevision(false)).toBe('Rechazada')
    expect(
      totalesRevision([
        { cantidad: 2, precio: 100, aprobado: null },
        { cantidad: 1, precio: 50, aprobado: true },
        { cantidad: 4, precio: 10, aprobado: false },
      ]),
    ).toEqual({ aprobado: 50, pendiente: 200 })
  })

  it('devolver a pendiente solo cuando cambia un dato revisable', () => {
    const aprobada = {
      aprobado: true as const,
      construccionId: 1,
      conceptoId: 2,
      unidadMedidaId: 3,
      insumoId: null,
      presupuestoItemId: null,
      cantidad: 2,
      precio: 100,
    }

    expect(reabreRevision(aprobada, { ...aprobada, precio: 150 })).toBe(true)
    expect(reabreRevision(aprobada, aprobada)).toBe(false)
    expect(reabreRevision({ ...aprobada, aprobado: null }, { ...aprobada, precio: 150 })).toBe(false)
    expect(reabreRevision({ ...aprobada, aprobado: false }, { ...aprobada, cantidad: 4 })).toBe(true)
  })
})
