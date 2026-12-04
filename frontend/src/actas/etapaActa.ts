export const etapaBorrador = 1
export const etapaEnRevision = 2
export const etapaRevisada = 3
export const etapaCerrada = 4

export type EtapaActa = 1 | 2 | 3 | 4

export function avisoEdicion(etapa: EtapaActa) {
  if (etapa === etapaEnRevision) {
    return 'El acta está en revisión'
  }

  if (etapa === etapaRevisada) {
    return 'El acta ya fue revisada; pídale al revisor o al administrador que la devuelva para editarla'
  }

  if (etapa === etapaCerrada) {
    return 'El acta está cerrada'
  }

  return null
}

const textos: Record<EtapaActa, string> = {
  1: 'Borrador',
  2: 'En revisión',
  3: 'Revisada',
  4: 'Cerrada',
}

const clases: Record<EtapaActa, string> = {
  1: 'acta-estado acta-estado-borrador',
  2: 'acta-estado acta-estado-revision',
  3: 'acta-estado acta-estado-revisada',
  4: 'acta-estado acta-estado-cerrada',
}

export function esEtapaActa(valor: number): valor is EtapaActa {
  return valor === 1 || valor === 2 || valor === 3 || valor === 4
}

export function textoEtapa(etapa: EtapaActa) {
  return textos[etapa]
}

export function claseEtapa(etapa: EtapaActa) {
  return clases[etapa]
}

export function avisoPendientes(cantidad: number) {
  return `Quedan ${cantidad} ítems sin revisar`
}

export type AccionesEtapa = {
  enviar: boolean
  devolver: boolean
  terminar: boolean
  terminarDeshabilitado: boolean
  avisoPendientes: string | null
  cerrar: boolean
  reabrir: boolean
  editarLineas: boolean
  revisarLineas: boolean
  guardar: boolean
  guardarRevision: boolean
  bannerDevolucion: string | null
  avisoLineas: string | null
}

export function accionesEtapa(entrada: {
  tipoUsuario: string | undefined
  etapa: EtapaActa
  editando: boolean
  pendientes: number
  comentarioDevolucion?: string | null
}): AccionesEtapa {
  const admin = entrada.tipoUsuario === 'Administrador'
  const arquitecto = entrada.tipoUsuario === 'Arquitecto'
  const contratista = entrada.tipoUsuario === 'Contratista'
  const revisor = entrada.tipoUsuario === 'Revisor'
  const borrador = entrada.etapa === etapaBorrador
  const enRevision = entrada.etapa === etapaEnRevision
  const revisada = entrada.etapa === etapaRevisada
  const cerrada = entrada.etapa === etapaCerrada
  const comentario = entrada.comentarioDevolucion?.trim() ?? ''

  return {
    enviar: entrada.editando && borrador && (admin || arquitecto || contratista),
    devolver: entrada.editando && (enRevision || revisada) && (revisor || admin),
    terminar: entrada.editando && enRevision && revisor,
    terminarDeshabilitado: entrada.pendientes > 0,
    avisoPendientes: entrada.editando && enRevision && revisor && entrada.pendientes > 0 ? avisoPendientes(entrada.pendientes) : null,
    cerrar: entrada.editando && revisada && admin,
    reabrir: entrada.editando && cerrada && admin,
    editarLineas: borrador && !revisor,
    revisarLineas: entrada.editando && enRevision && revisor,
    guardar: entrada.editando && borrador && !revisor,
    guardarRevision: entrada.editando && enRevision && revisor,
    bannerDevolucion: entrada.editando && borrador && comentario.length > 0 ? comentario : null,
    avisoLineas: entrada.editando && !borrador && !(enRevision && revisor) ? avisoEdicion(entrada.etapa) : null,
  }
}
