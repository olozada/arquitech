export const mensajeItemRequerido =
  'La obra tiene presupuesto aprobado. Seleccione el ítem o marque la línea como no presupuestada.'

export const mensajeMotivo = 'Indique por qué la línea no está en el presupuesto.'

export const minimoMotivo = 10

export const maximoMotivo = 300

export type MarcaPresupuesto = {
  presupuestoItemId: string | number | null
  noPresupuestado: boolean
  motivoNoPresupuestado: string
}

export function obraTieneItems(items: readonly unknown[] | undefined) {
  return (items?.length ?? 0) > 0
}

export function motivoValido(motivo: string) {
  const texto = motivo.trim()
  return texto.length >= minimoMotivo && texto.length <= maximoMotivo
}

export function errorItemPresupuesto(tieneItems: boolean, linea: MarcaPresupuesto) {
  if (!tieneItems || Number(linea.presupuestoItemId) > 0) {
    return null
  }

  if (!linea.noPresupuestado) {
    return mensajeItemRequerido
  }

  if (!motivoValido(linea.motivoNoPresupuestado)) {
    return mensajeMotivo
  }

  return null
}

export function valoresPresupuesto(linea: MarcaPresupuesto) {
  if (Number(linea.presupuestoItemId) > 0) {
    return {
      presupuestoItemId: Number(linea.presupuestoItemId),
      noPresupuestado: false,
      motivoNoPresupuestado: null as string | null,
    }
  }

  const motivo = linea.motivoNoPresupuestado.trim()
  return {
    presupuestoItemId: null as number | null,
    noPresupuestado: linea.noPresupuestado,
    motivoNoPresupuestado: linea.noPresupuestado && motivo.length > 0 ? motivo : null,
  }
}

export function ordenarItemsPorConcepto<T extends { conceptoId?: number | null }>(items: readonly T[], conceptoId: number) {
  if (conceptoId <= 0) {
    return [...items]
  }

  return [...items].sort((izquierda, derecha) => {
    const ordenIzquierda = izquierda.conceptoId === conceptoId ? 0 : 1
    const ordenDerecha = derecha.conceptoId === conceptoId ? 0 : 1
    return ordenIzquierda - ordenDerecha
  })
}

export function textoMotivo(motivo: string | null | undefined) {
  const texto = (motivo ?? '').trim()
  return texto.length === 0 ? null : texto
}

export function lineasConErrorEmision<T extends { clave: string; descripcion: string }>(mensaje: string, lineas: readonly T[]) {
  const coincidencia = /^Línea (.+?): /.exec(mensaje)
  if (!coincidencia) {
    return lineas.map((linea) => linea.clave)
  }

  const claves = lineas.filter((linea) => linea.descripcion === coincidencia[1]).map((linea) => linea.clave)
  return claves.length > 0 ? claves : lineas.map((linea) => linea.clave)
}
