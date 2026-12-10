import { describe, expect, it } from 'vitest'
import {
  contenidoMuestraPrecio,
  etiquetaTipoOperacion,
  lineasContenidoOperacion,
  paramsOperacionesRechazadas,
  validarNotaAtencion,
} from './rechazosMovil'

describe('rechazos del móvil en web', () => {
  it('arma los parámetros de la consulta', () => {
    expect(
      paramsOperacionesRechazadas({
        desde: '2026-06-01',
        hasta: '2026-06-30',
        usuarioId: 5,
        tipo: 'AgregarLinea',
        verAtendidas: false,
        pagina: 2,
      }),
    ).toEqual({
      desde: '2026-06-01',
      hasta: '2026-06-30',
      usuarioId: 5,
      tipo: 'AgregarLinea',
      atendidas: false,
      pagina: 2,
      tamano: 25,
    })

    expect(
      paramsOperacionesRechazadas({
        desde: '',
        hasta: '',
        usuarioId: 0,
        tipo: '',
        verAtendidas: true,
        pagina: 1,
      }).atendidas,
    ).toBe(true)
  })

  it('traduce el tipo de operación', () => {
    expect(etiquetaTipoOperacion('RegistrarRecepcion')).toBe('Registrar recepción')
    expect(etiquetaTipoOperacion('RevisarLinea')).toBe('Revisar línea del acta')
    expect(etiquetaTipoOperacion('Otro')).toBe('Otro')
  })

  it('valida la nota de atención entre 10 y 300 caracteres', () => {
    expect(validarNotaAtencion('corta')).toMatch(/al menos 10/)
    expect(validarNotaAtencion('x'.repeat(301))).toMatch(/no puede superar/)
    expect(validarNotaAtencion('  Nota válida de atención.  ')).toBeNull()
  })

  it('en recepciones del almacenista no muestra precios', () => {
    const operacion = {
      tipo: 'RegistrarRecepcion',
      perfil: 'Almacenista',
      contenido: {
        lineasRecepcion: [{ insumoId: 3, insumoNombre: 'Tubería PVC', cantidadConforme: 1, cantidadRechazada: 0, observacion: null }],
      },
    }

    expect(lineasContenidoOperacion(operacion).join(' ')).toContain('Tubería PVC')
    expect(lineasContenidoOperacion(operacion).join(' ')).not.toContain('Insumo 3')
    expect(contenidoMuestraPrecio(operacion)).toBe(false)
    expect(lineasContenidoOperacion(operacion).join(' ')).not.toMatch(/Precio/i)
  })

  it('en líneas de acta muestra precio salvo perfil restringido', () => {
    const conPrecio = {
      tipo: 'AgregarLinea',
      perfil: 'Arquitecto',
      contenido: { descripcion: 'Muro', cantidad: 2, precio: 50 },
    }
    expect(contenidoMuestraPrecio(conPrecio)).toBe(true)

    const sinPrecio = { ...conPrecio, perfil: 'Almacenista', contenido: { ...conPrecio.contenido, precio: 50 } }
    expect(contenidoMuestraPrecio(sinPrecio)).toBe(false)
  })

  it('muestra el nombre del ítem de presupuesto cuando viene del API', () => {
    const operacion = {
      tipo: 'AgregarLinea',
      perfil: 'Arquitecto',
      contenido: {
        presupuestoItemId: 12,
        itemPresupuestoDescripcion: 'Enchape cerámico',
      },
    }
    expect(lineasContenidoOperacion(operacion).join(' ')).toContain('Enchape cerámico')
    expect(lineasContenidoOperacion(operacion).join(' ')).not.toContain('Ítem de presupuesto: 12')
  })
})