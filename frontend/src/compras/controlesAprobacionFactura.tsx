import { Button, Form, OverlayTrigger, Tooltip } from 'react-bootstrap'
import { dinero } from '../actas/formato'
import {
  decisionAprobacion,
  etiquetaSinSegregacion,
  textoFiltroSinSegregacion,
  textoPuedeAprobarCompras,
  mostrarInterruptorAprobador,
  type FacturaAprobacion,
} from './aprobacionFactura'
import { etiquetaParametroCompras } from './toleranciaPrecio'

export function PanelAprobacionFactura({
  factura,
  administrador,
  guardando,
  alAprobar,
  alRechazar,
}: {
  factura: FacturaAprobacion
  administrador: boolean
  guardando: boolean
  alAprobar: () => void
  alRechazar: () => void
}) {
  const decision = decisionAprobacion(factura)
  const boton = (
    <Button
      type="button"
      variant="success"
      id="factura-aprobar"
      disabled={guardando || decision.aprobarDeshabilitado}
      onClick={alAprobar}
    >
      Aprobar
    </Button>
  )

  return (
    <div className="mb-3">
      <p className="mb-1">
        Diferencia: {dinero(decision.diferencia)} (incluye líneas no pedidas, lo facturado sin recibir y el descuadre) · Registrada por: {decision.registradoPor}
      </p>
      {decision.mostrarEtiqueta && <span className="badge text-bg-warning">{etiquetaSinSegregacion}</span>}
      {administrador && decision.mostrarAcciones && (
        <div className="catalogo-acciones mt-2">
          {decision.aprobarDeshabilitado ? (
            <OverlayTrigger placement="top" overlay={<Tooltip id="motivo-no-puede-aprobar">{decision.motivo}</Tooltip>}>
              <span className="d-inline-block">{boton}</span>
            </OverlayTrigger>
          ) : (
            boton
          )}
          {decision.aprobarDeshabilitado && (
            <p id="motivo-no-puede-aprobar-texto" className="text-danger mb-0">{decision.motivo}</p>
          )}
          <Button type="button" variant="outline-danger" id="factura-rechazar" disabled={guardando} onClick={alRechazar}>
            Rechazar
          </Button>
        </div>
      )}
    </div>
  )
}

export function FiltroSinSegregacion({ activo, alCambiar }: { activo: boolean; alCambiar: (valor: boolean) => void }) {
  return (
    <Form.Check
      id="facturas-sin-segregacion"
      label={textoFiltroSinSegregacion}
      checked={activo}
      onChange={(evento) => alCambiar(evento.target.checked)}
    />
  )
}

export function InterruptorAprobador({
  tipoSesion,
  tipoEditado,
  activo,
  alCambiar,
}: {
  tipoSesion: string | undefined
  tipoEditado: string
  activo: boolean
  alCambiar: (valor: boolean) => void
}) {
  if (!mostrarInterruptorAprobador(tipoSesion, tipoEditado)) {
    return null
  }

  return (
    <Form.Check
      className="mb-3"
      id="usuario-puede-aprobar-compras"
      label={textoPuedeAprobarCompras}
      checked={activo}
      onChange={(evento) => alCambiar(evento.target.checked)}
    />
  )
}

export function NombreParametro({ clave }: { clave: string }) {
  return <span>{etiquetaParametroCompras(clave)}</span>
}
