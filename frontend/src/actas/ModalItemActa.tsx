import { useEffect, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Button, Form, Modal, OverlayTrigger, Tooltip } from 'react-bootstrap'
import { consultarReferenciaPrecio } from '../api/actas'
import type { RegistroCatalogo } from '../catalogos/definiciones'
import { dinero, numero } from './formato'
import type { ItemPresupuestoActa, LineaFormulario } from './lineaActa'
import {
  etiquetaOrigen,
  justificacionValida,
  mostrarJustificacion,
  origenReferencia,
  parametrosReferencia,
  puedeGuardarLinea,
  superaUmbral,
  textoPorcentaje,
  verOrigen,
} from './referenciaPrecio'
import { errorItemPresupuesto, mensajeItemRequerido, motivoValido, obraTieneItems, ordenarItemsPorConcepto } from './itemPresupuesto'
import { Selector } from './SelectorCatalogo'

export function ModalItemActa({
  abierto,
  lineaClave,
  linea,
  tipoUsuario,
  errorJustificacion,
  construcciones,
  conceptos,
  unidades,
  insumos,
  itemsPresupuesto,
  alCerrar,
  alLinea,
  alGuardar,
  alEliminar,
  alDescartarError,
}: {
  abierto: boolean
  lineaClave: string | null
  linea: LineaFormulario
  tipoUsuario: string | undefined
  errorJustificacion: string | null
  construcciones: RegistroCatalogo[] | undefined
  conceptos: RegistroCatalogo[] | undefined
  unidades: RegistroCatalogo[] | undefined
  insumos: RegistroCatalogo[] | undefined
  itemsPresupuesto: ItemPresupuestoActa[] | undefined
  alCerrar: () => void
  alLinea: (linea: LineaFormulario) => void
  alGuardar: (superaReferencia: boolean) => void
  alEliminar: () => void
  alDescartarError: () => void
}) {
  const clave = JSON.stringify(parametrosReferencia(linea))
  const [claveEstable, setClaveEstable] = useState(clave)
  useEffect(() => {
    const id = window.setTimeout(() => setClaveEstable(clave), 300)
    return () => window.clearTimeout(id)
  }, [clave])
  const parametros = JSON.parse(claveEstable) as ReturnType<typeof parametrosReferencia>
  const referencia = useQuery({
    queryKey: ['referencia-precio', parametros],
    enabled: abierto && parametros != null,
    queryFn: () => consultarReferenciaPrecio(parametros!),
  })
  const precio = numero(linea.precio)
  const valorReferencia = referencia.data?.referencia
  const supera = precio != null && superaUmbral(precio, valorReferencia, referencia.data?.umbralPct ?? 0)
  const mostrarCampo = mostrarJustificacion(supera, errorJustificacion)
  const tieneItems = obraTieneItems(itemsPresupuesto)
  const itemsOrdenados = ordenarItemsPorConcepto(itemsPresupuesto ?? [], Number(linea.conceptoId))
  const errorPresupuesto = errorItemPresupuesto(tieneItems, linea)
  const puedeGuardar = puedeGuardarLinea(supera, linea.justificacionPrecio) && !errorJustificacion && errorPresupuesto == null
  const origen = referencia.data ? origenReferencia(referencia.data) : null
  const verDetalle = verOrigen(tipoUsuario) && origen != null

  return (
    <Modal show={abierto} onHide={alCerrar} centered>
      <Modal.Header closeButton>
        <Modal.Title>{lineaClave ? 'Modificar ítem' : 'Agregar ítem'}</Modal.Title>
      </Modal.Header>
      <Modal.Body>
        <Selector id="linea-construccion" etiqueta="Construcción" valor={Number(linea.construccionId)} opciones={construcciones} campo="descripcion" alCambiar={(id) => alLinea({ ...linea, construccionId: id ? String(id) : '', presupuestoItemId: '', noPresupuestado: false, motivoNoPresupuestado: '' })} />
        <Selector id="linea-concepto" etiqueta="Concepto" valor={Number(linea.conceptoId)} opciones={conceptos} campo="descripcion" alCambiar={(id) => alLinea({ ...linea, conceptoId: id ? String(id) : '' })} />
        {tieneItems && (
          <Form.Group className="mb-3" controlId="linea-presupuesto">
            <Form.Label>Ítem presupuesto</Form.Label>
            <Form.Select
              value={linea.presupuestoItemId}
              disabled={linea.noPresupuestado}
              isInvalid={errorPresupuesto === mensajeItemRequerido}
              onChange={(evento) => {
                const id = Number(evento.target.value)
                const item = itemsOrdenados.find((fila) => fila.id === id)
                if (!item) {
                  alLinea({ ...linea, presupuestoItemId: '' })
                  return
                }
                alLinea({
                  ...linea,
                  presupuestoItemId: String(item.id),
                  noPresupuestado: false,
                  motivoNoPresupuestado: '',
                  conceptoId: item.conceptoId ? String(item.conceptoId) : linea.conceptoId,
                  unidadMedidaId: item.unidadMedidaId ? String(item.unidadMedidaId) : linea.unidadMedidaId,
                  descripcion: item.descripcion,
                  precio: item.precio == null ? linea.precio : String(item.precio),
                })
              }}
            >
              <option value="">Seleccione</option>
              {itemsOrdenados.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.codigo} · {item.descripcion}
                </option>
              ))}
            </Form.Select>
            <Form.Check
              id="linea-no-presupuestado"
              className="mt-2"
              label="No presupuestado"
              checked={linea.noPresupuestado}
              onChange={(evento) =>
                alLinea({
                  ...linea,
                  noPresupuestado: evento.target.checked,
                  presupuestoItemId: evento.target.checked ? '' : linea.presupuestoItemId,
                  motivoNoPresupuestado: evento.target.checked ? linea.motivoNoPresupuestado : '',
                })
              }
            />
            {linea.noPresupuestado && (
              <Form.Control
                id="linea-motivo-no-presupuestado"
                className="mt-2"
                placeholder="Motivo"
                value={linea.motivoNoPresupuestado}
                maxLength={300}
                isInvalid={!motivoValido(linea.motivoNoPresupuestado)}
                onChange={(evento) => alLinea({ ...linea, motivoNoPresupuestado: evento.target.value })}
              />
            )}
            {errorPresupuesto && <div className="invalid-feedback d-block">{errorPresupuesto}</div>}
          </Form.Group>
        )}
        <Selector id="linea-um" etiqueta="Unidad de medida" valor={Number(linea.unidadMedidaId)} opciones={unidades} campo="nombre" alCambiar={(id) => alLinea({ ...linea, unidadMedidaId: id ? String(id) : '' })} />
        <Selector id="linea-material" etiqueta="Insumo" valor={Number(linea.insumoId)} opciones={insumos} campo="descripcion" alCambiar={(id) => alLinea({ ...linea, insumoId: id ? String(id) : '' })} />
        <Form.Group className="mb-3" controlId="linea-precio">
          <Form.Label>Precio</Form.Label>
          <Form.Control value={linea.precio} inputMode="decimal" onChange={(evento) => alLinea({ ...linea, precio: evento.target.value })} />
          {valorReferencia != null && (
            <Form.Text id="linea-referencia">
              {verDetalle && origen ? (
                <OverlayTrigger placement="top" overlay={<Tooltip>{etiquetaOrigen(origen)}</Tooltip>}>
                  <span>Ref. {dinero(valorReferencia, 2)}</span>
                </OverlayTrigger>
              ) : (
                <span>Ref. {dinero(valorReferencia, 2)}</span>
              )}
            </Form.Text>
          )}
          {supera && valorReferencia != null && precio != null && (
            <div className="text-danger" id="linea-supera">{textoPorcentaje(precio, valorReferencia)}</div>
          )}
        </Form.Group>
        {mostrarCampo && (
          <Form.Group className="mb-3" controlId="linea-justificacion">
            <Form.Label>Justificación</Form.Label>
            <Form.Control
              value={linea.justificacionPrecio}
              maxLength={300}
              isInvalid={Boolean(errorJustificacion) || !justificacionValida(linea.justificacionPrecio)}
              onChange={(evento) => {
                const justificacionPrecio = evento.target.value
                alLinea({ ...linea, justificacionPrecio })
                if (justificacionValida(justificacionPrecio)) {
                  alDescartarError()
                }
              }}
            />
            <Form.Control.Feedback type="invalid">
              {errorJustificacion ?? 'Indique la justificación (entre 10 y 300 caracteres).'}
            </Form.Control.Feedback>
          </Form.Group>
        )}
        <Form.Group className="mb-3" controlId="linea-cantidad">
          <Form.Label>Cantidad</Form.Label>
          <Form.Control value={linea.cantidad} inputMode="decimal" onChange={(evento) => alLinea({ ...linea, cantidad: evento.target.value })} />
        </Form.Group>
        <Form.Group controlId="linea-descripcion">
          <Form.Label>Descripción</Form.Label>
          <Form.Control value={linea.descripcion} maxLength={500} onChange={(evento) => alLinea({ ...linea, descripcion: evento.target.value })} />
        </Form.Group>
      </Modal.Body>
      <Modal.Footer>
        {lineaClave == null ? (
          <Button type="button" disabled={!puedeGuardar} onClick={() => alGuardar(supera)}>
            Agregar
          </Button>
        ) : (
          <>
            <Button type="button" disabled={!puedeGuardar} onClick={() => alGuardar(supera)}>
              Modificar
            </Button>
            <Button type="button" variant="danger" onClick={alEliminar}>
              Eliminar
            </Button>
          </>
        )}
        <Button type="button" variant="outline-secondary" onClick={alCerrar}>
          Cancelar
        </Button>
      </Modal.Footer>
    </Modal>
  )
}
