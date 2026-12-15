import { describe, expect, it } from 'vitest'
import {
  filtrarProductos,
  mensajeAltaProducto,
  mensajeConflictoCargue,
  mensajeCodigoRepetido,
  textoAccionCargue,
  textoResultadoCargue,
  textoTotalResultante,
} from './productosProveedor'

describe('vista previa de productos del proveedor', () => {
  it('traduce la clasificación de cada fila', () => {
    expect(textoAccionCargue('Nuevo')).toBe('Nuevo')
    expect(textoAccionCargue('ActualizaPrecio')).toBe('Actualiza precio')
    expect(textoAccionCargue('SinCambio')).toBe('Sin cambio')
    expect(textoAccionCargue('Omitido')).toBe('Omitido')
  })

  it('dice cuántos productos quedarán', () => {
    expect(textoTotalResultante(19)).toBe('Quedarán 19 productos')
    expect(textoTotalResultante(1)).toBe('Quedará 1 producto')
  })

  it('resume el cargue con nuevos, actualizados, unificados y omitidos', () => {
    expect(textoResultadoCargue({
      productosNuevos: 9,
      preciosActualizados: 1,
      unificados: 1,
      omitidos: 0,
    })).toBe('Productos nuevos: 9. Precios actualizados: 1. Unificados: 1. Omitidos: 0.')
  })
})

describe('alta manual', () => {
  it('responde el código repetido cuando el proveedor ya lo tiene', () => {
    expect(mensajeCodigoRepetido).toBe('Ese código ya existe para este proveedor')
    expect(mensajeAltaProducto(409)).toBe(mensajeCodigoRepetido)
    expect(mensajeAltaProducto(400)).toBeNull()
  })
})

describe('conflicto de cargue', () => {
  it('muestra el 409 del servidor tal cual', () => {
    const enCurso = 'Hay otro cargue de este proveedor en curso; intente de nuevo en unos segundos.'
    const cambio = 'Otro cargue cambió los productos de este proveedor; vuelva a cargar el archivo.'

    expect(mensajeConflictoCargue(409, enCurso)).toBe(enCurso)
    expect(mensajeConflictoCargue(409, cambio)).toBe(cambio)
    expect(mensajeConflictoCargue(409, cambio)).not.toBe(mensajeCodigoRepetido)
    expect(mensajeConflictoCargue(400, cambio)).toBeNull()
  })
})

describe('búsqueda', () => {
  it('filtra por código o descripción', () => {
    const productos = [
      { codigo: 'SKU-1', descripcion: 'Tornillo' },
      { codigo: 'SKU-2', descripcion: 'Varilla' },
    ]

    expect(filtrarProductos(productos, 'var')).toEqual([productos[1]])
    expect(filtrarProductos(productos, '  ')).toEqual(productos)
  })
})
