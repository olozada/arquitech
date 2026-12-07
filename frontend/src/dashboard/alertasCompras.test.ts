import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'
import type { Alerta } from '../api/dashboard'
import { claveAlertas } from '../api/dashboard'
import { FilaAlerta } from './FilaAlerta'
import { TablaAlertas } from './TablaAlertas'
import {
  codigosCompras,
  contarCompras,
  etiquetaAlertaCompra,
  filtrarPorGrupo,
  grupoAlerta,
  rutaAlertaCompra,
  sumarTotales,
  textoConteoCompras,
} from './alertasCompras'
import type { FiltroDashboard } from './filtroUrl'

const filtro: FiltroDashboard = {
  desde: '2026-01-01',
  hasta: '2026-12-07',
  construccionId: 0,
  contratistaId: 0,
  arquitectoId: 0,
  revisorId: 0,
  estado: '',
}

function alerta(parcial: Partial<Alerta> & Pick<Alerta, 'tipo'>): Alerta {
  return {
    severidad: 'Media',
    titulo: parcial.tipo,
    detalle: '',
    numeroActa: null,
    construccionId: 1,
    construccion: 'Obra',
    impacto: 1000,
    ...parcial,
  }
}

describe('alertas de compras', () => {
  it.each([
    ['A11', 'OC sin recepción', { ordenCompraId: 4 }, '/compras/ordenes/4'],
    ['A12', 'Recibido sin facturar', { ordenCompraId: 8 }, '/compras/ordenes/8'],
    ['A13', 'Factura sin decidir', { facturaId: 3, titulo: 'Factura con diferencias sin decidir: F-3' }, '/facturas/3'],
    [
      'A13',
      'Factura sin decidir',
      { facturaId: 9, titulo: 'Factura rechazada sin soporte: F-9', detalle: 'sin nota crédito' },
      '/facturas/9#soporte-rechazo',
    ],
    ['A14', 'Entrega parcial detenida', { ordenCompraId: 2 }, '/compras/ordenes/2'],
    ['A15', 'Rechazo sin reposición', { ordenCompraId: 6 }, '/compras/ordenes/6'],
  ] as const)('etiqueta %s y enlaza a su origen', (codigo, etiqueta, extra, ruta) => {
    expect(etiquetaAlertaCompra(codigo)).toBe(etiqueta)
    const fila = alerta({ tipo: codigo, ...extra })
    expect(rutaAlertaCompra(fila, '/Web/')).toBe(`/Web${ruta}`)

    const html = renderToStaticMarkup(
      createElement(FilaAlerta, {
        alerta: fila,
        alFiltrarConstruccion: () => undefined,
        alAbrirActa: () => undefined,
      }),
    )
    expect(html).toContain(etiqueta)
    expect(html).toContain(`href="${rutaAlertaCompra(fila)}"`)
  })

  it('agrupa A11–A15 en Compras, aparte de actas y presupuesto', () => {
    expect(grupoAlerta('A2')).toBe('Actas')
    expect(grupoAlerta('A8')).toBe('Presupuesto')
    expect(grupoAlerta('A10')).toBe('Presupuesto')
    for (const codigo of codigosCompras) {
      expect(grupoAlerta(codigo)).toBe('Compras')
    }

    const filas = [
      alerta({ tipo: 'A1' }),
      alerta({ tipo: 'A8' }),
      alerta({ tipo: 'A10' }),
      alerta({ tipo: 'A11' }),
      alerta({ tipo: 'A13' }),
    ]
    expect(filtrarPorGrupo(filas, 'Compras').map((fila) => fila.tipo)).toEqual(['A11', 'A13'])
    expect(filtrarPorGrupo(filas, 'Actas').map((fila) => fila.tipo)).toEqual(['A1'])
    expect(filtrarPorGrupo(filas, 'Presupuesto').map((fila) => fila.tipo)).toEqual(['A8', 'A10'])
  })

  it('cuenta el grupo Compras', () => {
    const filas = [alerta({ tipo: 'A1' }), alerta({ tipo: 'A11' }), alerta({ tipo: 'A15' }), alerta({ tipo: 'A10' })]
    expect(contarCompras(filas)).toBe(2)
    expect(sumarTotales([{ total: 2 }, { total: 0 }, { total: 1 }, { total: 4 }, { total: 0 }])).toBe(7)
    expect(textoConteoCompras(7)).toBe('Compras 7')
  })

  it('muestra el conteo de Compras en el encabezado del panel', () => {
    const consultas = new QueryClient({
      defaultOptions: { queries: { retry: false, staleTime: Infinity } },
    })
    const vacia = { alertas: [], total: 0, pagina: 1, tamano: 20 }
    consultas.setQueryData(claveAlertas(filtro, '', '', 1), {
      alertas: [alerta({ tipo: 'A1' }), alerta({ tipo: 'A11', ordenCompraId: 4 })],
      total: 2,
      pagina: 1,
      tamano: 20,
    })
    const totales: Record<string, number> = { A11: 2, A12: 0, A13: 1, A14: 4, A15: 0 }
    for (const codigo of codigosCompras) {
      consultas.setQueryData(claveAlertas(filtro, codigo, '', 1), { ...vacia, total: totales[codigo] })
    }

    const html = renderToStaticMarkup(
      createElement(
        QueryClientProvider,
        { client: consultas },
        createElement(TablaAlertas, { filtro, alFiltrarConstruccion: () => undefined }),
      ),
    )

    expect(html).toContain(textoConteoCompras(7))
    expect(html).toContain('Grupo de alertas')
    expect(html).toContain('>Compras<')
  })
})
