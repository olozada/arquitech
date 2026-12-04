import { Link } from 'react-router-dom'
import { Button, Form } from 'react-bootstrap'
import { mensajeError } from '../api/cliente'
import { HistorialAuditoria } from '../componentes/HistorialAuditoria'
import { EncabezadoActa } from '../actas/EncabezadoActa'
import { imprimir } from '../actas/lineaFormulario'
import { ModalItemActa } from '../actas/ModalItemActa'
import { TablaItemsActa } from '../actas/TablaItemsActa'
import { useTomaActa } from '../actas/useTomaActa'

export function TomaActas() {
  const {
    errorCarga, cargando, editando, numeroRuta, conflicto, recargarActa, administrador, acciones,
    pestana, setPestana, fechaInicial, fechaFinal, arquitectoId, revisorId, contratistaId, revisor,
    arquitectos, revisores, contratistas, setFechaInicial, setFechaFinal, setArquitectoId, setRevisorId,
    setContratistaId, abrirNuevaLinea, detalles, advertencias, sesion, total, pendiente, todosRechazados, hayRechazo, revisarLinea,
    abrirLinea, observacion, setObservacion, guardando, enviarRevision, devolverActa, terminarRevision, registrar, cambiarCierre, cancelar, numeroActa,
    modalAbierto, lineaClave, linea, construcciones, conceptos, unidades, insumos, itemsPresupuesto,
    setModalAbierto, setLinea, guardarLinea, eliminarLinea, errorJustificacion, descartarErrorJustificacion,
  } = useTomaActa()
  if (errorCarga) {
    return (
      <section>
        <p className="mb-2">
          <Link to="/actas">Volver a actas</Link>
        </p>
        <p>{mensajeError(errorCarga)}</p>
      </section>
    )
  }
  if (cargando) {
    return (
      <section>
        <p>Cargando acta…</p>
      </section>
    )
  }
  return (
    <section>
      <p className="mb-2">
        <Link to="/actas">Volver a actas</Link>
      </p>
      <h1>{editando ? `Acta N° ${numeroRuta}` : 'Toma de actas – Perfil Arquitecto'}</h1>
      {conflicto && (
        <p className="alert alert-warning" role="status">
          Otra persona modificó esta acta
          <Button type="button" size="sm" className="ms-2" variant="outline-dark" onClick={() => void recargarActa()}>
            Recargar
          </Button>
        </p>
      )}
      {acciones.bannerDevolucion && (
        <p className="alert alert-info" role="status">
          Devuelta a borrador: {acciones.bannerDevolucion}
        </p>
      )}
      {acciones.avisoLineas && (
        <p className="alert alert-warning" role="status">
          {acciones.avisoLineas}
        </p>
      )}
      {editando && administrador && (
        <div className="nav nav-tabs mb-3">
          <button type="button" className={pestana === 'acta' ? 'nav-link active' : 'nav-link'} onClick={() => setPestana('acta')}>
            Acta
          </button>
          <button type="button" className={pestana === 'historial' ? 'nav-link active' : 'nav-link'} onClick={() => setPestana('historial')}>
            Historial
          </button>
        </div>
      )}
      {pestana === 'historial' && editando ? (
        <HistorialAuditoria entidad="Acta" entidadId={String(numeroRuta)} />
      ) : (
      <>
      <EncabezadoActa fechaInicial={fechaInicial} fechaFinal={fechaFinal} arquitectoId={arquitectoId} revisorId={revisorId} contratistaId={contratistaId} bloqueado={!acciones.editarLineas || (editando && !administrador)} puedeAgregar={acciones.editarLineas} avisoEdicion={acciones.avisoLineas} revisor={revisor} arquitectos={arquitectos.data} revisores={revisores.data} contratistas={contratistas.data} alFechaInicial={setFechaInicial} alFechaFinal={setFechaFinal} alArquitecto={setArquitectoId} alRevisor={setRevisorId} alContratista={setContratistaId} alAgregar={abrirNuevaLinea} />

      <TablaItemsActa detalles={detalles} advertencias={advertencias} revisor={revisor} puedeEditar={acciones.editarLineas} puedeRevisar={acciones.revisarLineas} avisoEdicion={acciones.avisoLineas} administrador={administrador} tipoUsuario={sesion?.tipoUsuario} total={total} pendiente={pendiente} todosRechazados={todosRechazados} hayRechazo={hayRechazo} alRevisar={revisarLinea} alAbrir={abrirLinea} />

      <div className="catalogo-panel">
        <Form.Group controlId="acta-comentario">
          <Form.Label>Comentario</Form.Label>
          <Form.Control as="textarea" rows={3} maxLength={1000} value={observacion} disabled={!acciones.editarLineas || (editando && !administrador)} onChange={(evento) => setObservacion(evento.target.value)} />
        </Form.Group>
        <div className="catalogo-acciones mt-3">
          {(!editando || acciones.guardar || acciones.guardarRevision) && (
            <Button type="button" disabled={guardando} onClick={() => void registrar()}>
              {editando ? 'Guardar' : 'Registrar'}
            </Button>
          )}
          {acciones.enviar && (
            <Button type="button" variant="outline-primary" disabled={guardando} onClick={() => void enviarRevision()}>
              Enviar a revisión
            </Button>
          )}
          {acciones.devolver && (
            <Button type="button" variant="outline-warning" disabled={guardando} onClick={() => void devolverActa()}>
              Devolver
            </Button>
          )}
          {acciones.terminar && (
            <Button type="button" variant="outline-success" disabled={guardando || acciones.terminarDeshabilitado} title={acciones.avisoPendientes ?? undefined} onClick={() => void terminarRevision()}>
              Terminar revisión
            </Button>
          )}
          {acciones.avisoPendientes && <span className="text-warning">{acciones.avisoPendientes}</span>}
          {acciones.cerrar && (
            <Button type="button" variant="outline-danger" disabled={guardando} onClick={() => void cambiarCierre(true)}>
              Cerrar
            </Button>
          )}
          {acciones.reabrir && (
            <Button type="button" variant="outline-primary" disabled={guardando} onClick={() => void cambiarCierre(false)}>
              Reabrir
            </Button>
          )}
          <Button type="button" variant="outline-secondary" onClick={() => void cancelar()}>
            Cancelar
          </Button>
          {(editando || numeroActa != null) && (
            <Button type="button" variant="outline-primary" onClick={() => imprimir(numeroActa ?? numeroRuta)}>
              Imprimir
            </Button>
          )}
        </div>
      </div>

      <ModalItemActa abierto={modalAbierto} lineaClave={lineaClave} linea={linea} tipoUsuario={sesion?.tipoUsuario} errorJustificacion={errorJustificacion} construcciones={construcciones.data} conceptos={conceptos.data} unidades={unidades.data} insumos={insumos.data} itemsPresupuesto={itemsPresupuesto.data} alCerrar={() => setModalAbierto(false)} alLinea={setLinea} alGuardar={guardarLinea} alEliminar={eliminarLinea} alDescartarError={descartarErrorJustificacion} />
      </>
      )}
    </section>
  )
}
