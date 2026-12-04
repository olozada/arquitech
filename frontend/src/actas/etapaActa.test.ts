import { describe, expect, it } from 'vitest'
import { accionesEtapa, etapaBorrador, etapaCerrada, etapaEnRevision, etapaRevisada, textoEtapa } from './etapaActa'

const base = {
  editando: true,
  pendientes: 0,
  comentarioDevolucion: null as string | null,
}

describe('botones del acta por perfil y etapa', () => {
  it('en borrador el arquitecto, el contratista y el admin envían y editan', () => {
    for (const tipoUsuario of ['Arquitecto', 'Contratista', 'Administrador']) {
      const acciones = accionesEtapa({ ...base, tipoUsuario, etapa: etapaBorrador })
      expect(acciones.enviar).toBe(true)
      expect(acciones.editarLineas).toBe(true)
      expect(acciones.devolver).toBe(false)
      expect(acciones.terminar).toBe(false)
      expect(acciones.cerrar).toBe(false)
    }
  })

  it('el revisor no envía ni edita en borrador', () => {
    const acciones = accionesEtapa({ ...base, tipoUsuario: 'Revisor', etapa: etapaBorrador })
    expect(acciones.enviar).toBe(false)
    expect(acciones.editarLineas).toBe(false)
    expect(acciones.revisarLineas).toBe(false)
    expect(acciones.guardar).toBe(false)
  })

  it('en revisión el revisor revisa y devuelve; el admin devuelve y no termina', () => {
    const revisor = accionesEtapa({ ...base, tipoUsuario: 'Revisor', etapa: etapaEnRevision })
    expect(revisor.revisarLineas).toBe(true)
    expect(revisor.terminar).toBe(true)
    expect(revisor.terminarDeshabilitado).toBe(false)
    expect(revisor.devolver).toBe(true)
    expect(revisor.editarLineas).toBe(false)

    const admin = accionesEtapa({ ...base, tipoUsuario: 'Administrador', etapa: etapaEnRevision })
    expect(admin.devolver).toBe(true)
    expect(admin.terminar).toBe(false)
    expect(admin.revisarLineas).toBe(false)
    expect(admin.editarLineas).toBe(false)
  })

  it('terminar revisión queda deshabilitado mientras haya ítems sin revisar', () => {
    const acciones = accionesEtapa({ ...base, tipoUsuario: 'Revisor', etapa: etapaEnRevision, pendientes: 2 })
    expect(acciones.terminar).toBe(true)
    expect(acciones.terminarDeshabilitado).toBe(true)
    expect(acciones.avisoPendientes).toBe('Quedan 2 ítems sin revisar')
  })

  it('el admin cierra solo desde revisada y reabre desde cerrada', () => {
    const revisada = accionesEtapa({ ...base, tipoUsuario: 'Administrador', etapa: etapaRevisada })
    expect(revisada.cerrar).toBe(true)
    expect(revisada.reabrir).toBe(false)
    expect(revisada.devolver).toBe(true)

    const cerrada = accionesEtapa({ ...base, tipoUsuario: 'Administrador', etapa: etapaCerrada })
    expect(cerrada.cerrar).toBe(false)
    expect(cerrada.reabrir).toBe(true)
    expect(cerrada.editarLineas).toBe(false)
  })

  it('el banner de devolución solo aparece al volver a borrador', () => {
    const comentario = 'Corregir la cantidad del muro'
    expect(accionesEtapa({ ...base, tipoUsuario: 'Arquitecto', etapa: etapaBorrador, comentarioDevolucion: comentario }).bannerDevolucion).toBe(comentario)
    expect(accionesEtapa({ ...base, tipoUsuario: 'Arquitecto', etapa: etapaEnRevision, comentarioDevolucion: comentario }).bannerDevolucion).toBeNull()
    expect(accionesEtapa({ ...base, tipoUsuario: 'Arquitecto', etapa: etapaBorrador, comentarioDevolucion: '   ' }).bannerDevolucion).toBeNull()
  })

  it('nombra las cuatro etapas', () => {
    expect([textoEtapa(etapaBorrador), textoEtapa(etapaEnRevision), textoEtapa(etapaRevisada), textoEtapa(etapaCerrada)]).toEqual([
      'Borrador',
      'En revisión',
      'Revisada',
      'Cerrada',
    ])
  })
})
