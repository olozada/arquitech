import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { dinero } from '../actas/formato'
import type { Alerta } from '../api/dashboard'
import { FilaAlerta } from '../dashboard/FilaAlerta'
import { rutaObra } from '../dashboard/alertaA10'
import { BloqueRecibidoSinItem, EtiquetaMaterialRecibido } from './MaterialRecibidoVista'
import { mostrarRecibidoSinItem, textoMaterialNoSuma, tituloRecibidoSinItem, totalesSeguimiento } from './materialRecibido'

describe('material recibido', () => {
  it('la columna informativa no cambia el total ejecutado', () => {
    const sinCompras = totalesSeguimiento([{ valorEjecutado: 80 }], [{ valorEjecutado: 40 }], 0)
    const conCompras = totalesSeguimiento(
      [{ valorEjecutado: 80, materialRecibido: 12_500_000 } as { valorEjecutado: number }],
      [{ valorEjecutado: 40 }],
      12_500_000,
    )

    expect(conCompras.ejecutado).toBe(sinCompras.ejecutado)
    expect(conCompras.ejecutado).toBe(120)
    expect(conCompras.materialRecibido).toBe(12_500_000)
    const etiqueta = renderToStaticMarkup(createElement(EtiquetaMaterialRecibido))
    expect(etiqueta).toContain('Material recibido (informativo)')
    expect(etiqueta).toContain(textoMaterialNoSuma)
  })

  it('muestra el bloque de lo recibido sin ítem y lo omite si no hay filas', () => {
    expect(mostrarRecibidoSinItem([])).toBe(false)
    expect(renderToStaticMarkup(createElement(BloqueRecibidoSinItem, { filas: [] }))).toBe('')

    const html = renderToStaticMarkup(
      createElement(BloqueRecibidoSinItem, {
        filas: [{ codigo: '', descripcion: 'Suelto', materialRecibido: 30, valorEjecutado: 0 }],
      }),
    )
    expect(html).toContain(tituloRecibidoSinItem)
    expect(html).toContain('Suelto')
    expect(html).toContain(dinero(30, 2))
    expect(html).toContain(dinero(0, 2))
  })

  it('pinta A10 con el impacto y el enlace a la obra', () => {
    const alerta: Alerta = {
      tipo: 'A10',
      severidad: 'Media',
      titulo: 'Posible doble cobro de material: Cemento',
      detalle: 'El material Cemento en Obra uno se cobró en actas ($12.500.000) y también se recibió por compras ($80). Revise si se pagó dos veces.',
      numeroActa: null,
      construccionId: 4,
      construccion: 'Obra uno',
      impacto: 80,
    }
    const html = renderToStaticMarkup(
      createElement(FilaAlerta, {
        alerta,
        alFiltrarConstruccion: () => undefined,
        alAbrirActa: () => undefined,
      }),
    )

    expect(html).toContain('A10')
    expect(html).toContain(dinero(80))
    expect(html).toContain('>Obra uno</a>')
    expect(html).toContain(`href="${rutaObra(4)}"`)
    expect(rutaObra(4, '/Web/')).toBe('/Web/?construccionId=4')
  })
})
