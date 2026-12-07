import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { InterruptorAprobador, NombreParametro, PanelAprobacionFactura } from './controlesAprobacionFactura'
import {
  claveUmbral,
  etiquetaSinSegregacion,
  etiquetaUmbral,
  paramsSinSegregacion,
  textoErrorAprobacion,
  textoFiltroSinSegregacion,
} from './aprobacionFactura'
import { claveToleranciaPct, etiquetaToleranciaPct, etiquetaToleranciaValor } from './toleranciaPrecio'

describe('aprobación de facturas', () => {
  it('deshabilita Aprobar y muestra el motivo', () => {
    const html = renderToStaticMarkup(createElement(PanelAprobacionFactura, {
      administrador: true,
      guardando: false,
      alAprobar: () => undefined,
      alRechazar: () => undefined,
      factura: {
        estado: 'ConDiferencias',
        puedeAprobar: false,
        motivoNoPuedeAprobar: 'No puede aprobar una factura que usted registró o cuya orden de compra emitió.',
        diferencia: 1200,
        usuarioRegistro: 'Ana',
      },
    }))

    expect(html).toContain('disabled')
    expect(html).toContain('No puede aprobar una factura que usted registró o cuya orden de compra emitió.')
    expect(html).toContain('Registrada por: Ana')
    expect(html).toContain('incluye líneas no pedidas')
    expect(html).not.toContain(etiquetaSinSegregacion)
  })

  it('muestra la etiqueta cuando se aprobó sin segregación', () => {
    const html = renderToStaticMarkup(createElement(PanelAprobacionFactura, {
      administrador: true,
      guardando: false,
      alAprobar: () => undefined,
      alRechazar: () => undefined,
      factura: {
        estado: 'Aprobada',
        aprobacionSinSegregacion: true,
        puedeAprobar: false,
        diferencia: 800000,
        usuarioRegistro: 'Administrador',
      },
    }))

    expect(html).toContain(etiquetaSinSegregacion)
    expect(html).not.toContain('id="factura-aprobar"')
  })

  it('arma el filtro de aprobadas sin segregación', () => {
    expect(paramsSinSegregacion(true)).toEqual({ sinSegregacion: true })
    expect(paramsSinSegregacion(false)).toEqual({})
    expect(textoFiltroSinSegregacion).toBe('Aprobadas sin segregación')
  })

  it('muestra el interruptor solo al administrador', () => {
    const admin = renderToStaticMarkup(createElement(InterruptorAprobador, {
      tipoSesion: 'Administrador',
      tipoEditado: '1',
      activo: true,
      alCambiar: () => undefined,
    }))
    const arquitecto = renderToStaticMarkup(createElement(InterruptorAprobador, {
      tipoSesion: 'Arquitecto',
      tipoEditado: '1',
      activo: true,
      alCambiar: () => undefined,
    }))
    const contratista = renderToStaticMarkup(createElement(InterruptorAprobador, {
      tipoSesion: 'Administrador',
      tipoEditado: '3',
      activo: false,
      alCambiar: () => undefined,
    }))

    expect(admin).toContain('Puede aprobar compras')
    expect(admin).toContain('usuario-puede-aprobar-compras')
    expect(arquitecto).toBe('')
    expect(contratista).toBe('')
  })

  it('nombra el umbral junto a las tolerancias', () => {
    expect(renderToStaticMarkup(createElement(NombreParametro, { clave: claveUmbral }))).toContain(etiquetaUmbral)
    expect(renderToStaticMarkup(createElement(NombreParametro, { clave: claveToleranciaPct }))).toContain(etiquetaToleranciaPct)
    expect(renderToStaticMarkup(createElement(NombreParametro, { clave: 'ToleranciaPrecioValor' }))).toContain(etiquetaToleranciaValor)
  })

  it('usa el mensaje del servidor cuando rechaza la aprobación', () => {
    const mensaje = 'La diferencia de $600.000 supera $500.000. Debe aprobarla un aprobador de compras.'

    expect(textoErrorAprobacion({ response: { status: 400, data: { detail: mensaje } } })).toBe(mensaje)
    expect(textoErrorAprobacion({ response: { status: 409, data: { detail: 'Otra persona modificó la factura.' } } })).toBe('Otra persona modificó la factura.')
    expect(textoErrorAprobacion({ response: { status: 500, data: { detail: 'falla' } } })).toBeNull()
  })
})
