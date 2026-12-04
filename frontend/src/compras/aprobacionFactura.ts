export const etiquetaSinSegregacion = 'Aprobada sin segregación'

export const etiquetaUmbral = 'Umbral de aprobación de diferencias ($)'

export const claveUmbral = 'UmbralAprobacionDiferencia'

export const textoFiltroSinSegregacion = 'Aprobadas sin segregación'

export const textoPuedeAprobarCompras = 'Puede aprobar compras'

const tipoAdministrador = '1'

export type FacturaAprobacion = {
  estado?: string | null
  puedeAprobar?: boolean
  motivoNoPuedeAprobar?: string | null
  aprobacionSinSegregacion?: boolean
  diferencia?: number
  usuarioRegistro?: string | null
}

export function decisionAprobacion(factura: FacturaAprobacion) {
  const conDiferencias = factura.estado === 'ConDiferencias'
  const puede = factura.puedeAprobar === true
  const motivo = factura.motivoNoPuedeAprobar?.trim() || 'No puede aprobar esta factura.'
  return {
    mostrarAcciones: conDiferencias,
    aprobarDeshabilitado: !puede,
    motivo: puede ? null : motivo,
    mostrarEtiqueta: factura.aprobacionSinSegregacion === true,
    diferencia: factura.diferencia ?? 0,
    registradoPor: factura.usuarioRegistro?.trim() || 'Sin registro',
  }
}

export function paramsSinSegregacion(activo: boolean) {
  return activo ? { sinSegregacion: true as const } : {}
}

export function mostrarInterruptorAprobador(tipoSesion: string | undefined, tipoEditado: string) {
  return tipoSesion === 'Administrador' && tipoEditado === tipoAdministrador
}

export function etiquetaParametro(clave: string) {
  return clave === claveUmbral ? etiquetaUmbral : clave
}

export function textoErrorAprobacion(error: unknown) {
  const respuesta = (error as { response?: { status?: number; data?: { detail?: string; title?: string } } } | null)?.response
  const estado = respuesta?.status
  const detalle = respuesta?.data?.detail?.trim() || respuesta?.data?.title?.trim()
  if ((estado === 400 || estado === 409) && detalle) {
    return detalle
  }

  return null
}
