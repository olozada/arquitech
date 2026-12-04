import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { FilaAlerta } from '../dashboard/FilaAlerta'
import { TablaItemsActa } from './TablaItemsActa'
import type { LineaBorrador } from './useBorradorActa'
import {
  errorItemPresupuesto,
  lineasConErrorEmision,
  mensajeItemRequerido,
  mensajeMotivo,
  ordenarItemsPorConcepto,
  valoresPresupuesto,
} from './itemPresupuesto'

describe('ítem de presupuesto', () => {
  it('exige ítem solo cuando la obra tiene ítems', () => {
    const vacia = { presupuestoItemId: '', noPresupuestado: false, motivoNoPresupuestado: '' }

    expect(errorItemPresupuesto(false, vacia)).toBeNull()
    expect(errorItemPresupuesto(true, vacia)).toBe(mensajeItemRequerido)
    expect(errorItemPresupuesto(true, { ...vacia, presupuestoItemId: '4' })).toBeNull()
  })

  it('pide el motivo solo cuando la línea está marcada', () => {
    const marcada = { presupuestoItemId: '', noPresupuestado: true, motivoNoPresupuestado: 'corto' }

    expect(errorItemPresupuesto(true, marcada)).toBe(mensajeMotivo)
    expect(errorItemPresupuesto(true, { ...marcada, motivoNoPresupuestado: 'No estaba en el presupuesto' })).toBeNull()
    expect(valoresPresupuesto({ presupuestoItemId: '8', noPresupuestado: true, motivoNoPresupuestado: 'No estaba en el presupuesto' })).toEqual({
      presupuestoItemId: 8,
      noPresupuestado: false,
      motivoNoPresupuestado: null,
    })
  })

  it('ordena primero los ítems del concepto elegido', () => {
    const orden = ordenarItemsPorConcepto(
      [
        { id: 1, conceptoId: 9, descripcion: 'Otro' },
        { id: 2, conceptoId: 3, descripcion: 'Del concepto' },
        { id: 3, conceptoId: null, descripcion: 'Libre' },
      ],
      3,
    )

    expect(orden.map((item) => item.descripcion)).toEqual(['Del concepto', 'Otro', 'Libre'])
  })

  it('muestra la etiqueta y el motivo en la tabla y en A8', () => {
    const linea: LineaBorrador = {
      clave: 'srv-1',
      id: 1,
      tipoUsuarioId: 2,
      tipoUsuario: 'Arquitecto',
      construccionId: 1,
      construccion: 'Casa',
      conceptoId: 2,
      concepto: 'Muro',
      unidadMedidaId: 1,
      unidadMedida: 'm2',
      insumoId: null,
      insumo: null,
      cantidad: 1,
      precio: 10,
      descripcion: 'Pañete',
      aprobado: true,
      presupuestoItemId: null,
      justificacionPrecio: null,
      superaReferencia: false,
      noPresupuestado: true,
      motivoNoPresupuestado: 'No estaba en el presupuesto',
    }
    const tabla = renderToStaticMarkup(
      createElement(TablaItemsActa, {
        detalles: [linea],
        revisor: false,
        puedeEditar: true,
        puedeRevisar: false,
        avisoEdicion: null,
        administrador: true,
        tipoUsuario: 'Administrador',
        total: 10,
        pendiente: 0,
        todosRechazados: false,
        hayRechazo: false,
        alRevisar: () => undefined,
        alAbrir: () => undefined,
      }),
    )
    const alerta = renderToStaticMarkup(
      createElement(FilaAlerta, {
        alerta: {
          tipo: 'A8',
          severidad: 'Media',
          titulo: 'Ejecutado no presupuestado: acta 9',
          detalle: 'Obra: Gas. No estaba en el presupuesto',
          numeroActa: 9,
          construccionId: 1,
          construccion: 'Obra',
          impacto: 1000,
        },
        alFiltrarConstruccion: () => undefined,
        alAbrirActa: () => undefined,
      }),
    )

    expect(tabla).toContain('No presupuestado')
    expect(tabla).toContain('No estaba en el presupuesto')
    expect(alerta).toContain('No estaba en el presupuesto')
  })

  it('marca la línea de la orden que el servidor rechazó', () => {
    const lineas = [
      { clave: 'a', descripcion: 'Varilla', presupuestoItemId: '', noPresupuestado: false, motivoNoPresupuestado: '' },
      { clave: 'b', descripcion: 'Cemento', presupuestoItemId: '3', noPresupuestado: false, motivoNoPresupuestado: '' },
    ]

    expect(errorItemPresupuesto(true, lineas[0])).toBe(mensajeItemRequerido)
    expect(errorItemPresupuesto(true, lineas[1])).toBeNull()
    expect(lineasConErrorEmision(`Línea Varilla: ${mensajeItemRequerido}`, lineas)).toEqual(['a'])
  })
})
