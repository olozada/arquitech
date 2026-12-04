import { Fragment, useState } from 'react'
import { Button, Form, OverlayTrigger, Table, Tooltip } from 'react-bootstrap'
import { AlertTriangle } from 'lucide-react'
import { dinero } from './formato'
import { debeMostrarAlerta, textoAlerta } from './referenciaPrecio'
import { textoRevision } from './estadoRevision'
import { advertenciasDeLinea, agruparAdvertencias, type AdvertenciaActa } from './advertenciasActa'
import { AvisosTraslape } from './AvisosTraslape'
import { perfilDeNuevoItem } from '../auth/perfiles'
import type { LineaBorrador } from './useBorradorActa'

export function TablaItemsActa({
  detalles,
  revisor,
  puedeEditar,
  puedeRevisar,
  avisoEdicion,
  administrador,
  tipoUsuario,
  total,
  pendiente,
  todosRechazados,
  hayRechazo,
  alRevisar,
  alAbrir,
  advertencias = [],
}: {
  detalles: LineaBorrador[]
  revisor: boolean
  puedeEditar: boolean
  puedeRevisar: boolean
  avisoEdicion: string | null
  administrador: boolean
  tipoUsuario: string | undefined
  total: number
  pendiente: number
  todosRechazados: boolean
  hayRechazo: boolean
  alRevisar: (clave: string, aprobado: boolean) => void
  alAbrir: (item: LineaBorrador) => void
  advertencias?: readonly AdvertenciaActa[]
}) {
  const [soloPendientes, setSoloPendientes] = useState(false)
  const visibles = puedeRevisar && soloPendientes ? detalles.filter((item) => item.aprobado == null) : detalles
  const grupos = agruparAdvertencias(advertencias)
  const columnas = (puedeRevisar || !revisor ? 1 : 0) + 10
  return (
    <div className="catalogo-panel">
      {grupos.acta.length > 0 && <AvisosTraslape avisos={grupos.acta} />}
      {puedeRevisar && (
        <Form.Check
          id="acta-solo-pendientes"
          className="mb-2"
          label="Solo pendientes"
          checked={soloPendientes}
          onChange={(evento) => setSoloPendientes(evento.target.checked)}
        />
      )}
      {visibles.length === 0 ? (
        <p>No hay ítems.</p>
      ) : (
        <div className="table-responsive">
          <Table hover className="catalogo-tabla mb-0">
            <thead>
              <tr>
                {(puedeRevisar || !revisor) && <th>{puedeRevisar ? 'Revisión' : 'Seleccionar'}</th>}
                <th>Perfil</th>
                <th>Estado</th>
                <th>Construcción</th>
                <th>Concepto</th>
                <th>Insumo</th>
                <th>UM</th>
                <th>Cantidad</th>
                <th>Precio</th>
                <th>Descripción</th>
                <th>Subtotal</th>
              </tr>
            </thead>
            <tbody>
              {visibles.map((item) => {
                const avisos = advertenciasDeLinea(grupos, item.id)
                return (
                <Fragment key={item.clave}>
                <tr>
                  {(puedeRevisar || !revisor) && (
                    <td>
                      {puedeRevisar ? (
                        <div className="d-flex gap-1">
                          <Button type="button" size="sm" variant={item.aprobado === true ? 'success' : 'outline-success'} onClick={() => alRevisar(item.clave, true)}>
                            Aprobar
                          </Button>
                          <Button type="button" size="sm" variant={item.aprobado === false ? 'danger' : 'outline-danger'} onClick={() => alRevisar(item.clave, false)}>
                            Rechazar
                          </Button>
                        </div>
                      ) : (
                        (administrador || item.tipoUsuarioId === perfilDeNuevoItem(tipoUsuario).id) && (
                          <Button type="button" size="sm" variant="outline-primary" disabled={!puedeEditar} title={puedeEditar ? undefined : avisoEdicion ?? undefined} onClick={() => alAbrir(item)}>
                            Seleccionar
                          </Button>
                        )
                      )}
                    </td>
                  )}
                  <td>{item.tipoUsuario}</td>
                  <td>{textoRevision(item.aprobado)}</td>
                  <td>{item.construccion}</td>
                  <td>{item.concepto}</td>
                  <td>{item.insumo ?? ''}</td>
                  <td>{item.unidadMedida}</td>
                  <td>{item.cantidad}</td>
                  <td>
                    {dinero(item.precio, 2)}
                    {debeMostrarAlerta(item.superaReferencia) && (
                      <OverlayTrigger placement="top" overlay={<Tooltip>{textoAlerta(item.justificacionPrecio)}</Tooltip>}>
                        <span className="ms-1 text-danger" aria-label="Supera la referencia">
                          <AlertTriangle size={16} />
                        </span>
                      </OverlayTrigger>
                    )}
                  </td>
                  <td>
                    {item.descripcion}
                    {item.noPresupuestado && (
                      <OverlayTrigger placement="top" overlay={<Tooltip>{item.motivoNoPresupuestado || 'Sin motivo'}</Tooltip>}>
                        <span className="badge text-bg-warning ms-1" title={item.motivoNoPresupuestado ?? ''}>
                          No presupuestado
                        </span>
                      </OverlayTrigger>
                    )}
                  </td>
                  <td>{dinero(item.aprobado === false ? 0 : item.cantidad * item.precio, 2)}</td>
                </tr>
                {avisos.length > 0 && (
                  <tr>
                    <td colSpan={columnas}>
                      <AvisosTraslape avisos={avisos} />
                    </td>
                  </tr>
                )}
                </Fragment>
                )
              })}
            </tbody>
          </Table>
        </div>
      )}
      <p className="total-acta">Aprobado {dinero(total, 2)} · Pendiente {dinero(pendiente, 2)}</p>
      {todosRechazados && <p>Todos los ítems están rechazados. El valor del acta es 0.</p>}
      {hayRechazo && !todosRechazados && <p>Los ítems rechazados suman 0.</p>}
    </div>
  )
}
