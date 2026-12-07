import { dinero } from '../actas/formato'
import type { Alerta } from '../api/dashboard'
import { rutaObra } from './alertaA10'
import { etiquetaAlertaCompra, rutaAlertaCompra, textoEnlaceCompra } from './alertasCompras'

const notaA2 =
  'El precio de un ítem del acta puede incluir mano de obra. A2 es una referencia para negociar, no un sobrecosto confirmado.'

export function FilaAlerta({
  alerta,
  alFiltrarConstruccion,
  alAbrirActa,
}: {
  alerta: Alerta
  alFiltrarConstruccion: (id: number) => void
  alAbrirActa: (numero: number) => void
}) {
  const etiqueta = etiquetaAlertaCompra(alerta.tipo)
  const ruta = rutaAlertaCompra(alerta)
  return (
    <tr>
      <td className="alerta-tipo">
        {alerta.tipo}
        {etiqueta ? <div className="alerta-etiqueta">{etiqueta}</div> : null}
      </td>
      <td className="alerta-severidad">
        <span className={`severidad severidad-${alerta.severidad.toLowerCase()}`}>{alerta.severidad}</span>
      </td>
      <td title={alerta.tipo === 'A2' ? notaA2 : alerta.detalle}>
        {alerta.titulo}
        {alerta.tipo === 'A8' && <div>{alerta.detalle}</div>}
      </td>
      <td className="alerta-construccion">
        {alerta.tipo === 'A10' && alerta.construccionId ? (
          <a href={rutaObra(alerta.construccionId)}>{alerta.construccion}</a>
        ) : alerta.construccionId ? (
          <button type="button" className="btn btn-link p-0" onClick={() => alFiltrarConstruccion(alerta.construccionId!)}>
            {alerta.construccion}
          </button>
        ) : (
          (alerta.construccion ?? '—')
        )}
      </td>
      <td className="alerta-impacto">{alerta.impacto === null ? '—' : dinero(alerta.impacto)}</td>
      <td className="alerta-acta">
        {ruta ? (
          <a href={ruta}>{textoEnlaceCompra(alerta)}</a>
        ) : alerta.numeroActa ? (
          <button type="button" className="btn btn-link p-0" onClick={() => alAbrirActa(alerta.numeroActa!)}>
            N° {alerta.numeroActa}
          </button>
        ) : (
          '—'
        )}
      </td>
    </tr>
  )
}
