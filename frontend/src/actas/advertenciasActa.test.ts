import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it } from 'vitest'
import { AvisosTraslape } from './AvisosTraslape'
import {
  advertenciasDeLinea,
  agruparAdvertencias,
  hayAdvertencias,
  rutaActa,
  type AdvertenciaActa,
} from './advertenciasActa'

function aviso(parcial: Partial<AdvertenciaActa> & Pick<AdvertenciaActa, 'numeroActaRelacionada' | 'lineaRelacionadaId'>): AdvertenciaActa {
  return {
    codigo: 'A3',
    mensaje: parcial.mensaje ?? `Ya cobró en el acta ${parcial.numeroActaRelacionada}.`,
    lineaId: parcial.lineaId,
    construccionId: parcial.construccionId ?? 1,
    conceptoId: parcial.conceptoId ?? 2,
    numeroActaRelacionada: parcial.numeroActaRelacionada,
    lineaRelacionadaId: parcial.lineaRelacionadaId,
  }
}

describe('advertencias del acta', () => {
  it('agrupa por lineaId y deja sin lineaId como aviso del acta', () => {
    const grupos = agruparAdvertencias([
      aviso({ lineaId: 10, numeroActaRelacionada: 1, lineaRelacionadaId: 20 }),
      aviso({ lineaId: 10, numeroActaRelacionada: 2, lineaRelacionadaId: 21 }),
      aviso({ lineaId: 11, numeroActaRelacionada: 3, lineaRelacionadaId: 22 }),
      aviso({ lineaId: null, numeroActaRelacionada: 4, lineaRelacionadaId: 23 }),
    ])

    expect(advertenciasDeLinea(grupos, 10)).toHaveLength(2)
    expect(advertenciasDeLinea(grupos, 11).map((item) => item.numeroActaRelacionada)).toEqual([3])
    expect(advertenciasDeLinea(grupos, null)).toEqual([])
    expect(grupos.acta.map((item) => item.numeroActaRelacionada)).toEqual([4])
    expect(hayAdvertencias(grupos)).toBe(true)
  })

  it('sin advertencias no muestra nada', () => {
    const grupos = agruparAdvertencias([])
    expect(grupos.acta).toEqual([])
    expect(grupos.porLinea.size).toBe(0)
    expect(hayAdvertencias(grupos)).toBe(false)
    expect(hayAdvertencias(agruparAdvertencias(null))).toBe(false)
    expect(renderToStaticMarkup(createElement(AvisosTraslape, { avisos: [] }))).toBe('')
  })

  it('renderiza el aviso amarillo con el enlace al acta relacionada', () => {
    const html = renderToStaticMarkup(
      createElement(AvisosTraslape, {
        avisos: [
          aviso({ lineaId: 10, numeroActaRelacionada: 8, lineaRelacionadaId: 40, mensaje: 'El contratista ya cobró Pañete en Torre en el acta 8.' }),
          aviso({ lineaId: 10, numeroActaRelacionada: 9, lineaRelacionadaId: 41, mensaje: 'El contratista ya cobró Pañete en Torre en el acta 9.' }),
        ],
      }),
    )

    expect(html).toContain('alert-warning')
    expect(html).not.toContain('alert-danger')
    expect(html).toContain('El contratista ya cobró Pañete en Torre en el acta 8.')
    expect(html).toContain('El contratista ya cobró Pañete en Torre en el acta 9.')
    expect(html).toContain(`href="${rutaActa(8)}"`)
    expect(html).toContain('target="_blank"')
    expect(html).toContain('>Ver acta 8<')
    expect(html).toContain('>Ver acta 9<')
    expect(rutaActa(8, '/Web/')).toBe('/Web/actas/8')
  })
})
