export type AdvertenciaActa = {
  codigo: string
  mensaje: string
  numeroActaRelacionada: number
  lineaRelacionadaId: number
  lineaId?: number | null
  construccionId?: number
  conceptoId?: number
}

export type GruposAdvertencia = {
  acta: AdvertenciaActa[]
  porLinea: Map<number, AdvertenciaActa[]>
}

export function agruparAdvertencias(advertencias: readonly AdvertenciaActa[] | null | undefined): GruposAdvertencia {
  const acta: AdvertenciaActa[] = []
  const porLinea = new Map<number, AdvertenciaActa[]>()
  for (const aviso of advertencias ?? []) {
    if (aviso.lineaId == null) {
      acta.push(aviso)
      continue
    }

    const lista = porLinea.get(aviso.lineaId) ?? []
    lista.push(aviso)
    porLinea.set(aviso.lineaId, lista)
  }

  return { acta, porLinea }
}

export function advertenciasDeLinea(grupos: GruposAdvertencia, lineaId: number | null) {
  if (lineaId == null) {
    return []
  }

  return grupos.porLinea.get(lineaId) ?? []
}

export function hayAdvertencias(grupos: GruposAdvertencia) {
  return grupos.acta.length > 0 || grupos.porLinea.size > 0
}

export function rutaActa(numero: number, base = import.meta.env.BASE_URL) {
  const prefijo = base.endsWith('/') ? base.slice(0, -1) : base
  return `${prefijo}/actas/${numero}`
}
