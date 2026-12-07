import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { PanelAprobacionFactura } from './controlesAprobacionFactura'
import {
  armarSolicitudNota,
  bloqueSoporte,
  candidatasReemplazo,
  etiquetaEstadoFactura,
  mensajeNotaCredito,
  paramsSoportePendiente,
  textoColumnaSoporte,
  textoFiltroSinSoporte,
  totalesNota,
  validarLineaNota,
} from './notaCredito'
import { BloqueSoporteRechazo, FiltroSinSoporte } from './soporteRechazoFactura'

const lineaBase = {
  cantidad: 2,
  valor: 200,
  cantidadFacturada: 10,
  valorFacturado: 1000,
}

describe('totales de la nota crédito', () => {
  it('suma el subtotal y prorratea el IVA', () => {
    expect(totalesNota([200, 50], { subtotal: 1000, iva: 190 })).toEqual({
      subtotal: 250,
      iva: 47.5,
      total: 297.5,
    })
  })

  it('usa el IVA del documento cuando acredita todo el subtotal', () => {
    expect(totalesNota([800, 200], { subtotal: 1000, iva: 190 })).toEqual({
      subtotal: 1000,
      iva: 190,
      total: 1190,
    })
    expect(totalesNota([1000], { subtotal: 1000, iva: 0 })).toEqual({
      subtotal: 1000,
      iva: 0,
      total: 1000,
    })
  })

  it('arma la solicitud con los totales y omite las líneas en cero', () => {
    const resultado = armarSolicitudNota({
      numero: ' NC-1 ',
      fecha: '2026-12-05',
      cufe: ' ',
      subtotalDocumento: 1000,
      ivaDocumento: 0,
      lineas: [
        {
          facturaDetalleId: 7,
          cantidadTexto: '10',
          valorTexto: '1000',
          cantidadFacturada: 10,
          valorFacturado: 1000,
        },
        {
          facturaDetalleId: 8,
          cantidadTexto: '',
          valorTexto: '0',
          cantidadFacturada: 1,
          valorFacturado: 50,
        },
      ],
    })

    expect(resultado).toEqual({
      solicitud: {
        numero: 'NC-1',
        fecha: '2026-12-05',
        cufe: null,
        origen: 1,
        subtotal: 1000,
        iva: 0,
        total: 1000,
        detalles: [{ facturaDetalleId: 7, cantidad: 10, valor: 1000 }],
      },
    })
  })
})

describe('validación por línea', () => {
  it('acepta la cantidad y el valor facturados', () => {
    expect(validarLineaNota({ ...lineaBase, cantidad: 10, valor: 1000 })).toBeNull()
  })

  it('rechaza cantidad o valor negativos', () => {
    expect(validarLineaNota({ ...lineaBase, cantidad: -1 })).toBe(
      'Cantidad y valor de la nota deben ser cero o positivos.',
    )
  })

  it('rechaza lo que supera lo facturado, descontando notas previas', () => {
    expect(validarLineaNota({ ...lineaBase, cantidad: 10.0002 })).toBe(
      'La nota supera la cantidad facturada en una línea.',
    )
    expect(validarLineaNota({ ...lineaBase, valor: 1000.02 })).toBe(
      'La nota supera el valor facturado en una línea.',
    )
    expect(validarLineaNota({
      ...lineaBase,
      cantidad: 3,
      valor: 200,
      cantidadYaAcreditada: 8,
      valorYaAcreditado: 900,
    })).toBe('La nota supera la cantidad facturada en una línea.')
    expect(validarLineaNota({
      ...lineaBase,
      cantidad: 2,
      valor: 100,
      cantidadYaAcreditada: 8,
      valorYaAcreditado: 900,
    })).toBeNull()
  })

  it('pide número, fecha y un valor antes de enviar', () => {
    expect(armarSolicitudNota({
      numero: ' ',
      fecha: '2026-12-05',
      cufe: '',
      subtotalDocumento: 100,
      ivaDocumento: 0,
      lineas: [],
    })).toEqual({ error: 'Indique el número de la nota crédito.' })
    expect(armarSolicitudNota({
      numero: 'NC-2',
      fecha: '',
      cufe: '',
      subtotalDocumento: 100,
      ivaDocumento: 0,
      lineas: [],
    })).toEqual({ error: 'Indique la fecha de la nota crédito.' })
    expect(armarSolicitudNota({
      numero: 'NC-2',
      fecha: '2026-12-05',
      cufe: '',
      subtotalDocumento: 100,
      ivaDocumento: 0,
      lineas: [{
        facturaDetalleId: 1,
        cantidadTexto: '0',
        valorTexto: '',
        cantidadFacturada: 1,
        valorFacturado: 100,
      }],
    })).toEqual({ error: 'Indique la cantidad o el valor a acreditar.' })
  })
})

describe('estados del bloque de soporte', () => {
  const factura = {
    estado: 'Rechazada',
    soporteRechazo: 'Pendiente',
    subtotalDocumento: 1000,
    iva: 0,
    detalles: [{ id: 1, insumo: 'Cemento', descripcion: 'Cemento gris', cantidad: 10, precio: 100, subtotal: 1000 }],
  }

  function html(props: Parameters<typeof BloqueSoporteRechazo>[0]) {
    return renderToStaticMarkup(createElement(MemoryRouter, null, createElement(BloqueSoporteRechazo, props)))
  }

  const acciones = {
    administrador: true,
    guardando: false,
    error: null,
    alRegistrar: () => undefined,
    alReemplazar: () => undefined,
    alAbrirReemplazo: () => undefined,
    alLimpiarError: () => undefined,
  }

  it('ofrece nota crédito y reemplazo cuando está pendiente', () => {
    const marcado = html({ ...acciones, factura })

    expect(bloqueSoporte({ estado: 'Rechazada', soporteRechazo: 'Pendiente', administrador: true }).puedeReemplazar).toBe(true)
    expect(marcado).toContain('Soporte del rechazo')
    expect(marcado).toContain('Estado: Pendiente')
    expect(marcado).toContain('Registrar nota crédito')
    expect(marcado).toContain('Marcar reemplazo')
  })

  it('cierra las acciones con nota total o reemplazo', () => {
    const total = html({ ...acciones, factura: { ...factura, soporteRechazo: 'NotaCreditoTotal' } })
    const reemplazo = html({
      ...acciones,
      factura: { ...factura, soporteRechazo: 'Reemplazada', reemplazadaPor: { id: 9, numero: 'F-9' } },
    })

    expect(total).toContain('Estado: Nota crédito total')
    expect(total).not.toContain('Registrar nota crédito')
    expect(reemplazo).toContain('Estado: Reemplazada')
    expect(reemplazo).toContain('factura F-9')
    expect(reemplazo).not.toContain('id="soporte-registrar"')
    expect(etiquetaEstadoFactura('Rechazada', 'NotaCreditoTotal')).toBe('Rechazada · Nota crédito total')
    expect(etiquetaEstadoFactura('Conciliada', null)).toBe('Conciliada')
    expect(etiquetaEstadoFactura('ConDiferencias', null)).toBe('Con diferencias')
    expect(etiquetaEstadoFactura('Aprobada', null, true)).toBe('Anulada por nota crédito')
  })

  it('permite otra nota parcial y no el reemplazo', () => {
    const parcial = html({ ...acciones, factura: { ...factura, soporteRechazo: 'NotaCreditoParcial' } })

    expect(parcial).toContain('Estado: Nota crédito parcial')
    expect(parcial).toContain('Registrar nota crédito')
    expect(parcial).not.toContain('id="soporte-reemplazar"')
  })

  it('oculta las acciones a quien no es administrador', () => {
    const marcado = html({ ...acciones, administrador: false, factura })

    expect(marcado).toContain('Estado: Pendiente')
    expect(marcado).not.toContain('Registrar nota crédito')
  })

  it('muestra el mensaje del servidor en el formulario', () => {
    const conflicto = 'Ya existe una nota crédito con ese número para el proveedor.'
    const cufe = 'Ya existe una nota crédito con ese CUFE.'
    const supera = 'La nota supera la cantidad facturada en una línea.'
    const marcado = html({ ...acciones, factura, error: conflicto, vistaInicial: 'nota' })

    expect(marcado).toContain('id="nota-credito-error"')
    expect(marcado).toContain(conflicto)
    expect(mensajeNotaCredito({ response: { status: 409, data: { detail: conflicto } } })).toBe(conflicto)
    expect(mensajeNotaCredito({ response: { status: 409, data: { detail: cufe } } })).toBe(cufe)
    expect(mensajeNotaCredito({ response: { status: 400, data: { detail: supera } } })).toBe(supera)
    expect(mensajeNotaCredito({ response: { status: 500, data: { detail: 'falla' } } })).toBeNull()
  })

  it('con diferencias muestra la aprobación y no el soporte pendiente', () => {
    const soporte = html({
      ...acciones,
      factura: { ...factura, estado: 'ConDiferencias', soporteRechazo: null },
    })
    const aprobacion = renderToStaticMarkup(createElement(PanelAprobacionFactura, {
      administrador: true,
      guardando: false,
      alAprobar: () => undefined,
      alRechazar: () => undefined,
      factura: {
        estado: 'ConDiferencias',
        puedeAprobar: false,
        motivoNoPuedeAprobar: 'No puede aprobar una factura que usted registró o cuya orden de compra emitió.',
        diferencia: 500,
        usuarioRegistro: 'Ana',
      },
    }))

    expect(soporte).toBe('')
    expect(aprobacion).toContain('id="factura-aprobar"')
    expect(aprobacion).toContain('disabled')
    expect(aprobacion).toContain('Registrada por: Ana')
    expect(aprobacion).toContain('No puede aprobar una factura que usted registró o cuya orden de compra emitió.')
  })
})

describe('filtro del listado', () => {
  it('pide las rechazadas sin soporte', () => {
    expect(paramsSoportePendiente(true)).toEqual({ soporteRechazo: 1 })
    expect(paramsSoportePendiente(false)).toEqual({})
    expect(textoFiltroSinSoporte).toBe('Rechazadas sin soporte')
    expect(textoColumnaSoporte('NotaCreditoTotal', false)).toBe('Nota crédito total')
    expect(textoColumnaSoporte(null, true)).toBe('Pendiente')
    expect(textoColumnaSoporte(undefined, false)).toBe('')
    expect(textoColumnaSoporte(null, false, true)).toBe('Anulada por nota crédito')
    expect(textoColumnaSoporte('Pendiente', true, true)).toBe('Anulada por nota crédito')
    expect(renderToStaticMarkup(createElement(FiltroSinSoporte, { activo: true, alCambiar: () => undefined }))).toContain(
      'Rechazadas sin soporte',
    )
  })

  it('deja solo facturas del mismo proveedor y las mismas órdenes', () => {
    const items = [
      { id: 1, numero: 'F-1', ordenesCompraIds: [4, 8] },
      { id: 2, numero: 'F-2', ordenesCompraIds: [8, 4] },
      { id: 3, numero: 'F-3', ordenesCompraIds: [4] },
      { id: 4, numero: 'F-4', ordenCompra: 'OC-10' },
    ]

    expect(candidatasReemplazo(1, [8, 4], null, items).map((item) => item.numero)).toEqual(['F-2'])
    expect(candidatasReemplazo(1, [], 'OC-10', items).map((item) => item.numero)).toEqual(['F-4'])
  })
})
