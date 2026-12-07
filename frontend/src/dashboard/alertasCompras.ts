const etiquetasCompras: Record<string, string> = {
  A11: 'OC sin recepción',
  A12: 'Recibido sin facturar',
  A13: 'Factura sin decidir',
  A14: 'Entrega parcial detenida',
  A15: 'Rechazo sin reposición',
}

export const codigosActas = ['A1', 'A2', 'A3', 'A4', 'A5'] as const
export const codigosPresupuesto = ['A6', 'A7', 'A8', 'A10'] as const
export const codigosCompras = ['A11', 'A12', 'A13', 'A14', 'A15'] as const

export const grupoActas = 'Actas'
export const grupoPresupuesto = 'Presupuesto'
export const grupoCompras = 'Compras'

const anclaSoporteRechazo = '#soporte-rechazo'
const pesoSeveridad: Record<string, number> = { Alta: 0, Media: 1, Baja: 2 }

export function grupoAlerta(tipo: string) {
  if ((codigosCompras as readonly string[]).includes(tipo)) return grupoCompras
  if ((codigosPresupuesto as readonly string[]).includes(tipo)) return grupoPresupuesto
  if ((codigosActas as readonly string[]).includes(tipo)) return grupoActas
  return 'Otro'
}

export function codigosDelGrupo(grupo: string) {
  if (grupo === grupoActas) return codigosActas
  if (grupo === grupoPresupuesto) return codigosPresupuesto
  if (grupo === grupoCompras) return codigosCompras
  return []
}

export function etiquetaAlertaCompra(codigo: string) {
  return etiquetasCompras[codigo] ?? ''
}

export function opcionAlertaCompra(codigo: string) {
  const etiqueta = etiquetaAlertaCompra(codigo)
  return etiqueta ? `${codigo} ${etiqueta}` : codigo
}

export function esRechazoSinSoporte(alerta: { tipo: string; titulo: string; detalle: string }) {
  if (alerta.tipo !== 'A13') return false
  return `${alerta.titulo} ${alerta.detalle}`.toLocaleLowerCase('es').includes('rechaz')
}

export function rutaAlertaCompra(
  alerta: {
    tipo: string
    titulo: string
    detalle: string
    ordenCompraId?: number | null
    facturaId?: number | null
  },
  base = import.meta.env.BASE_URL,
) {
  if (grupoAlerta(alerta.tipo) !== grupoCompras) return null
  const prefijo = base.endsWith('/') ? base.slice(0, -1) : base
  if (alerta.facturaId) {
    const ancla = esRechazoSinSoporte(alerta) ? anclaSoporteRechazo : ''
    return `${prefijo}/facturas/${alerta.facturaId}${ancla}`
  }

  if (alerta.ordenCompraId) {
    return `${prefijo}/compras/ordenes/${alerta.ordenCompraId}`
  }

  return null
}

export function textoEnlaceCompra(alerta: { facturaId?: number | null; ordenCompraId?: number | null }) {
  if (alerta.facturaId) return `Factura ${alerta.facturaId}`
  if (alerta.ordenCompraId) return `OC ${alerta.ordenCompraId}`
  return ''
}

export function contarCompras<T extends { tipo: string }>(alertas: readonly T[]) {
  return alertas.filter((alerta) => grupoAlerta(alerta.tipo) === grupoCompras).length
}

export function sumarTotales(paginas: readonly { total: number }[]) {
  return paginas.reduce((suma, pagina) => suma + pagina.total, 0)
}

export function textoConteoCompras(total: number) {
  return `Compras ${total}`
}

export function filtrarPorGrupo<T extends { tipo: string }>(alertas: readonly T[], grupo: string) {
  if (!grupo) return [...alertas]
  return alertas.filter((alerta) => grupoAlerta(alerta.tipo) === grupo)
}

export function ordenarComoTablero<T extends { severidad: string; impacto?: number | null }>(alertas: readonly T[]) {
  return [...alertas].sort((a, b) => {
    const porSeveridad = (pesoSeveridad[a.severidad] ?? 9) - (pesoSeveridad[b.severidad] ?? 9)
    if (porSeveridad !== 0) return porSeveridad
    return (b.impacto ?? 0) - (a.impacto ?? 0)
  })
}
