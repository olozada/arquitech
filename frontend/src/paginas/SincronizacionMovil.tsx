import { useState } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Button, Col, Form, Modal, Row, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { hoyIso, inicioDeMesIso } from '../actas/formato'
import { mensajeError } from '../api/cliente'
import { useAtenderOperacionRechazada, useOperacionesRechazadas, type OperacionRechazada } from '../api/operacionesRechazadas'
import { esAdministrador } from '../auth/perfiles'
import { useSesion } from '../auth/contextoSesion'
import { listarTodo } from '../api/pagina'
import {
  etiquetaEstadoOperacion,
  etiquetaTipoOperacion,
  fechaHoraIso,
  lineasContenidoOperacion,
  referenciaOrigen,
  textoAtencion,
  tiposOperacionMovil,
  validarNotaAtencion,
  type FiltroRechazosMovil,
} from '../movil/rechazosMovil'

type UsuarioResumen = { id: number; nombre: string; usuario: string }

export function SincronizacionMovil() {
  const { sesion } = useSesion()
  const [filtro, setFiltro] = useState<FiltroRechazosMovil>({
    desde: inicioDeMesIso(),
    hasta: hoyIso(),
    usuarioId: 0,
    tipo: '',
    verAtendidas: false,
    pagina: 1,
  })
  const [aplicado, setAplicado] = useState(filtro)
  const [seleccion, setSeleccion] = useState<OperacionRechazada | null>(null)
  const [nota, setNota] = useState('')
  const consulta = useOperacionesRechazadas(aplicado)
  const atender = useAtenderOperacionRechazada()
  const usuarios = useQuery({
    queryKey: ['usuarios-filtro-rechazos'],
    queryFn: async () => listarTodo<UsuarioResumen>('/api/usuarios'),
  })

  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/" replace />
  }

  const pagina = consulta.data
  const totalPaginas = Math.max(1, Math.ceil((pagina?.total ?? 0) / (pagina?.tamano || 1)))

  async function confirmarAtencion() {
    if (!seleccion) {
      return
    }

    const error = validarNotaAtencion(nota)
    if (error) {
      await Swal.fire({ icon: 'warning', title: 'Nota no válida', text: error })
      return
    }

    try {
      await atender.mutateAsync({ id: seleccion.id, nota: nota.trim() })
      await consulta.refetch()
      setSeleccion(null)
      setNota('')
      await Swal.fire({ icon: 'success', title: 'Marcada como atendida', timer: 1800, showConfirmButton: false })
    } catch (error) {
      const estado = (error as { response?: { status?: number } }).response?.status
      if (estado === 409) {
        await consulta.refetch()
        setSeleccion(null)
        setNota('')
        await Swal.fire({
          icon: 'info',
          title: 'Ya fue atendida',
          text: 'Otra persona la marcó como atendida. La lista se actualizó.',
        })
        return
      }

      await Swal.fire({ icon: 'error', title: 'No se pudo guardar', text: mensajeError(error) })
    }
  }

  return (
    <section>
      <h1>Sincronización móvil</h1>
      <p>Operaciones del celular que el servidor rechazó o dejó en conflicto. Corrija por la vía normal y deje una nota de atención.</p>
      <Form
        className="catalogo-panel mb-3"
        onSubmit={(evento) => {
          evento.preventDefault()
          setAplicado({ ...filtro, pagina: 1 })
        }}
      >
        <Row className="g-2">
          <Col md={3}>
            <Form.Group controlId="rechazos-desde">
              <Form.Label>Desde</Form.Label>
              <Form.Control type="date" value={filtro.desde} onChange={(evento) => setFiltro({ ...filtro, desde: evento.target.value })} />
            </Form.Group>
          </Col>
          <Col md={3}>
            <Form.Group controlId="rechazos-hasta">
              <Form.Label>Hasta</Form.Label>
              <Form.Control type="date" value={filtro.hasta} onChange={(evento) => setFiltro({ ...filtro, hasta: evento.target.value })} />
            </Form.Group>
          </Col>
          <Col md={3}>
            <Form.Group controlId="rechazos-usuario">
              <Form.Label>Usuario</Form.Label>
              <Form.Select
                value={filtro.usuarioId}
                onChange={(evento) => setFiltro({ ...filtro, usuarioId: Number(evento.target.value) })}
              >
                <option value={0}>Todos</option>
                {(usuarios.data ?? []).map((item) => (
                  <option key={item.id} value={item.id}>
                    {item.nombre}
                  </option>
                ))}
              </Form.Select>
            </Form.Group>
          </Col>
          <Col md={3}>
            <Form.Group controlId="rechazos-tipo">
              <Form.Label>Tipo de operación</Form.Label>
              <Form.Select value={filtro.tipo} onChange={(evento) => setFiltro({ ...filtro, tipo: evento.target.value })}>
                <option value="">Todos</option>
                {tiposOperacionMovil.map((tipo) => (
                  <option key={tipo} value={tipo}>
                    {etiquetaTipoOperacion(tipo)}
                  </option>
                ))}
              </Form.Select>
            </Form.Group>
          </Col>
          <Col xs={12} className="d-flex align-items-end gap-3">
            <Form.Check
              id="rechazos-ver-atendidas"
              label="Solo atendidas"
              checked={filtro.verAtendidas}
              onChange={(evento) => setFiltro({ ...filtro, verAtendidas: evento.target.checked })}
            />
            <Button type="submit">Filtrar</Button>
          </Col>
        </Row>
      </Form>
      {consulta.isLoading ? <p>Cargando rechazos…</p> : null}
      {consulta.isError ? <p className="text-danger">{mensajeError(consulta.error)}</p> : null}
      {pagina && (
        <>
          <div className="table-responsive catalogo-panel">
            <Table hover size="sm" className="mb-0">
              <thead>
                <tr>
                  <th>Fecha</th>
                  <th>Usuario</th>
                  <th>Tipo</th>
                  <th>Acta / OC</th>
                  <th>Mensaje del servidor</th>
                  <th>Estado</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {pagina.items.map((fila) => {
                  const origen = referenciaOrigen(fila)
                  return (
                    <tr key={fila.id}>
                      <td>{fechaHoraIso(fila.recibidaEn)}</td>
                      <td>
                        {fila.usuarioNombre}
                        <div className="text-muted small">{fila.perfil}</div>
                      </td>
                      <td>{etiquetaTipoOperacion(fila.tipo)}</td>
                      <td>
                        {origen.ruta ? <Link to={origen.ruta}>{origen.etiqueta}</Link> : origen.etiqueta}
                      </td>
                      <td>{fila.mensaje?.trim() || '—'}</td>
                      <td>
                        {etiquetaEstadoOperacion(fila.estado)} · {textoAtencion(fila.atendidaEn)}
                      </td>
                      <td>
                        <Button type="button" size="sm" variant="outline-primary" onClick={() => setSeleccion(fila)}>
                          Ver
                        </Button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </Table>
          </div>
          {pagina.items.length === 0 ? <p>No hay operaciones con ese filtro.</p> : null}
          <div className="catalogo-acciones mt-3">
            <Button
              type="button"
              variant="outline-secondary"
              size="sm"
              disabled={aplicado.pagina <= 1}
              onClick={() => setAplicado((actual) => ({ ...actual, pagina: actual.pagina - 1 }))}
            >
              Anterior
            </Button>
            <span>
              Página {aplicado.pagina} de {totalPaginas} · {pagina.total} en total
            </span>
            <Button
              type="button"
              variant="outline-secondary"
              size="sm"
              disabled={aplicado.pagina >= totalPaginas}
              onClick={() => setAplicado((actual) => ({ ...actual, pagina: actual.pagina + 1 }))}
            >
              Siguiente
            </Button>
          </div>
        </>
      )}
      <Modal show={seleccion !== null} onHide={() => setSeleccion(null)} size="lg">
        {seleccion ? (
          <>
            <Modal.Header closeButton>
              <Modal.Title>{etiquetaTipoOperacion(seleccion.tipo)}</Modal.Title>
            </Modal.Header>
            <Modal.Body>
              <p className="mb-2">
                <strong>Usuario:</strong> {seleccion.usuarioNombre} ({seleccion.perfil}) ·{' '}
                <strong>Dispositivo:</strong> {seleccion.dispositivoNombre}
              </p>
              <p className="mb-2">
                <strong>Recibida:</strong> {fechaHoraIso(seleccion.recibidaEn)} ·{' '}
                <strong>Estado:</strong> {etiquetaEstadoOperacion(seleccion.estado)}
              </p>
              <p className="mb-3">
                <strong>Mensaje del servidor:</strong> {seleccion.mensaje?.trim() || '—'}
              </p>
              <h3 className="h6">Contenido registrado en el celular</h3>
              <ul className="mb-3">
                {lineasContenidoOperacion(seleccion).map((linea) => (
                  <li key={linea}>{linea}</li>
                ))}
              </ul>
              {seleccion.atendidaEn ? (
                <div className="alert alert-secondary mb-0">
                  Atendida por {seleccion.atendidaPorNombre ?? 'administrador'} el {fechaHoraIso(seleccion.atendidaEn)}.
                  {seleccion.notaAtencion ? (
                    <>
                      <br />
                      Nota: {seleccion.notaAtencion}
                    </>
                  ) : null}
                </div>
              ) : (
                <Form.Group controlId="rechazo-nota-atencion">
                  <Form.Label>Nota de atención</Form.Label>
                  <Form.Control
                    as="textarea"
                    rows={3}
                    maxLength={300}
                    value={nota}
                    onChange={(evento) => setNota(evento.target.value)}
                    placeholder="Qué se hizo en el sistema para resolverlo (mínimo 10 caracteres)."
                  />
                </Form.Group>
              )}
            </Modal.Body>
            <Modal.Footer>
              <Button type="button" variant="outline-secondary" onClick={() => setSeleccion(null)}>
                Cerrar
              </Button>
              {!seleccion.atendidaEn ? (
                <Button type="button" variant="primary" disabled={atender.isPending} onClick={() => void confirmarAtencion()}>
                  Marcar atendida
                </Button>
              ) : null}
            </Modal.Footer>
          </>
        ) : null}
      </Modal>
    </section>
  )
}