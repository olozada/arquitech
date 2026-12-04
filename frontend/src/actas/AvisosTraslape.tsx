import { rutaActa, type AdvertenciaActa } from './advertenciasActa'

export function AvisosTraslape({ avisos }: { avisos: readonly AdvertenciaActa[] }) {
  if (avisos.length === 0) {
    return null
  }

  return (
    <>
      {avisos.map((aviso, indice) => (
        <p key={`${aviso.numeroActaRelacionada}-${aviso.lineaRelacionadaId}-${indice}`} className="alert alert-warning aviso-traslape mb-1" role="status">
          {aviso.mensaje}{' '}
          <a href={rutaActa(aviso.numeroActaRelacionada)} target="_blank" rel="noreferrer">
            Ver acta {aviso.numeroActaRelacionada}
          </a>
        </p>
      ))}
    </>
  )
}
