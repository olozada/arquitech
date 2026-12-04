import { describe, expect, it } from 'vitest'
import { textoRevision, totalesRevision } from './estadoRevision'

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
})
