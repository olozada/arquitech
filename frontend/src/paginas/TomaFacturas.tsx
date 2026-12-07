import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Button, Col, Form, Row, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { Selector } from '../actas/SelectorCatalogo'
import { useCatalogo } from '../actas/useCatalogo'
import { dinero, numero as leerNumero } from '../actas/formato'
import { cliente, mensajeError } from '../api/cliente'
import type { Factura, FacturaResumen, FacturaSolicitud, LineaFacturaSolicitud } from '../api/facturas'
import { listarTodo } from '../api/pagina'
import { useSesion } from '../auth/contextoSesion'
import { esAdministrador } from '../auth/perfiles'
import { PanelAprobacionFactura } from '../compras/controlesAprobacionFactura'
import { textoErrorAprobacion } from '../compras/aprobacionFactura'
import {
  bloqueSoporte,
  candidatasReemplazo,
  etiquetaEstadoFactura,
  mensajeNotaCredito,
  type CandidataReemplazo,
  type SolicitudNotaCredito,
} from '../compras/notaCredito'
import { BloqueSoporteRechazo } from '../compras/soporteRechazoFactura'
import { textoCruce } from '../compras/reglas'
import { textoToleranciaAplicada } from '../compras/toleranciaPrecio'

type LineaLocal = LineaFacturaSolicitud & { clave: string; construccion: string; insumo: string; unidad: string; resultadoCruce?: string | null }

type PrecioProveedor = { id: number; descripcion: string; precio: number }

const hoy = () => new Date().toISOString().slice(0, 10)

export function TomaFacturas() {
  const { id } = useParams()
  const facturaId = Number(id)
  const editando = Number.isInteger(facturaId) && facturaId > 0
  const { sesion } = useSesion()
  const administrador = esAdministrador(sesion?.tipoUsuario)
  const consultas = useQueryClient()
  const navegar = useNavigate()
  const proveedores = useCatalogo('proveedores')
  const construcciones = useCatalogo('construcciones')
  const insumos = useQuery({
    queryKey: ['insumos-factura'],
    queryFn: async () => {
      const data = await listarTodo<{
        id: number
        codigo: string | null
        descripcion: string
        unidadCompra: string
        unidadUso: string
        activo: boolean
      }>('/api/insumos')
      return data.filter((insumo) => insumo.activo)
    },
  })
  const factura = useQuery({
    queryKey: ['factura', facturaId],
    enabled: editando,
    queryFn: async () => (await cliente.get<Factura>(`/api/facturas/${facturaId}`)).data,
    staleTime: Infinity,
  })
  const [numero, setNumero] = useState('')
  const [fechaValor, setFechaValor] = useState(hoy)
  const [proveedorId, setProveedorId] = useState(0)
  const [ordenCompra, setOrdenCompra] = useState('')
  const [ordenesIds, setOrdenesIds] = useState<number[]>([])
  const [subtotalDocumento, setSubtotalDocumento] = useState('')
  const [ivaDocumento, setIvaDocumento] = useState('0')
  const [totalDocumento, setTotalDocumento] = useState('')
  const [estadoFactura, setEstadoFactura] = useState('')
  const [observacion, setObservacion] = useState('')
  const [lineas, setLineas] = useState<LineaLocal[]>([])
  const [rowVersion, setRowVersion] = useState<string | null>(null)
  const [guardando, setGuardando] = useState(false)
  const [errorSoporte, setErrorSoporte] = useState<string | null>(null)
  const [cicloSoporte, setCicloSoporte] = useState(0)
  const [pedirReemplazo, setPedirReemplazo] = useState(false)
  const [linea, setLinea] = useState(lineaVacia)
  const parametros = useQuery({
    queryKey: ['parametros-compras'],
    enabled: administrador,
    queryFn: async () =>
      (await cliente.get<{ clave: string; valor: number }[]>('/api/parametros/compras')).data,
  })
  const ordenesProveedor = useQuery({
    queryKey: ['ordenes-factura', proveedorId],
    enabled: proveedorId > 0 && administrador,
    queryFn: async () =>
      (await cliente.get<{ items: { id: number; numeroTexto: string; estado: string }[] }>('/api/ordenes-compra', {
        params: { proveedorId, tamano: 100 },
      })).data.items,
  })
  const precios = useQuery({
    queryKey: ['proveedor-materiales', proveedorId, 'agregados'],
    enabled: proveedorId > 0,
    queryFn: async () => (await cliente.get<PrecioProveedor[]>(`/api/proveedores/${proveedorId}/materiales`)).data,
  })
  const toleranciaAplicada = editando && factura.data ? textoToleranciaAplicada(factura.data) : null
  const vistaSoporte = bloqueSoporte({
    estado: factura.data?.estado,
    soporteRechazo: factura.data?.soporteRechazo,
    administrador,
  })
  const notasCredito = useQuery({
    queryKey: ['notas-credito', facturaId],
    enabled: editando && vistaSoporte.puedeRegistrar,
    queryFn: async () =>
      (await cliente.get<{ detalles: { facturaDetalleId: number; cantidad: number; valor: number }[] }[]>(
        `/api/facturas/${facturaId}/notas-credito`,
      )).data,
  })
  const candidatas = useQuery({
    queryKey: ['facturas-reemplazo', facturaId, proveedorId, ordenesIds.join(',')],
    enabled: editando && pedirReemplazo && proveedorId > 0,
    queryFn: () => facturasParaReemplazo(facturaId, proveedorId, ordenesIds, ordenCompra),
  })
  useEffect(() => {
    const cargada = factura.data
    if (!cargada) {
      return
    }

    setNumero(cargada.numero)
    setFechaValor(cargada.fecha.slice(0, 10))
    setProveedorId(cargada.proveedorId)
    setOrdenCompra(cargada.ordenCompra ?? '')
    setOrdenesIds(cargada.ordenesCompraIds ?? [])
    setSubtotalDocumento(String(cargada.subtotalDocumento ?? ''))
    setIvaDocumento(String(cargada.iva ?? 0))
    setTotalDocumento(String(cargada.total ?? ''))
    setEstadoFactura(cargada.estado ?? '')
    setObservacion(cargada.observacion ?? '')
    setRowVersion(cargada.rowVersion)
    setLineas(cargada.detalles.map((detalle) => ({
      clave: String(detalle.id),
      construccionId: detalle.construccionId,
      construccion: detalle.construccion,
      insumoId: detalle.insumoId,
      insumo: detalle.codigoInsumo ? `${detalle.codigoInsumo} ${detalle.insumo}` : detalle.insumo,
      unidadMedidaId: detalle.unidadMedidaId,
      unidad: detalle.unidadMedida,
      cantidad: detalle.cantidad,
      precio: detalle.precio,
      descripcion: detalle.descripcion,
      ordenCompraDetalleId: detalle.ordenCompraDetalleId,
      resultadoCruce: detalle.resultadoCruce,
    })))
  }, [factura.data])

  const total = useMemo(
    () => lineas.reduce((suma, item) => suma + item.cantidad * item.precio, 0),
    [lineas],
  )
  const soloLectura = editando && !administrador
  const opcionesInsumo = (insumos.data ?? []).map((insumo) => ({
    id: insumo.id,
    descripcion: insumo.codigo ? `${insumo.codigo} ${insumo.descripcion}` : insumo.descripcion,
    unidad: (insumo.unidadCompra || insumo.unidadUso || '').trim(),
    activo: true,
  }))
  const insumoElegido = opcionesInsumo.find((item) => item.id === Number(linea.insumoId))

  function agregarLinea() {
    const cantidad = leerNumero(String(linea.cantidad))
    const precio = leerNumero(String(linea.precio))
    const construccion = (construcciones.data ?? []).find((item) => item.id === Number(linea.construccionId))
    const insumo = opcionesInsumo.find((item) => item.id === Number(linea.insumoId))
    if (!construccion || !insumo || cantidad == null || cantidad <= 0 || precio == null || precio < 0) {
      void Swal.fire({ icon: 'warning', title: 'Falta información', text: 'Indique construcción, insumo, cantidad y precio.' })
      return
    }

    setLineas((actuales) => [
      ...actuales,
      {
        clave: crypto.randomUUID(),
        construccionId: construccion.id,
        construccion: String(construccion.descripcion ?? ''),
        insumoId: insumo.id,
        insumo: insumo.descripcion,
        unidadMedidaId: null,
        unidad: insumo.unidad,
        cantidad,
        precio,
        descripcion: linea.descripcion.trim(),
      },
    ])
    setLinea(lineaVacia())
  }

  function elegirInsumo(insumoId: number) {
    const precioLista = (precios.data ?? []).find((item) => item.id === insumoId)?.precio
    setLinea((actual) => ({
      ...actual,
      insumoId: String(insumoId),
      precio: precioLista != null && Number(actual.precio) === 0 ? String(precioLista) : actual.precio,
    }))
  }

  async function guardar() {
    if (ordenesIds.length === 0) {
      const aviso = await Swal.fire({
        icon: 'warning',
        title: 'Sin orden de compra',
        text: 'La factura no está ligada a una orden de compra. Quedará con diferencias y deberá aprobarse con justificación.',
        showCancelButton: true,
        confirmButtonText: 'Guardar',
        cancelButtonText: 'Cancelar',
      })
      if (!aviso.isConfirmed) {
        return
      }
    }

    const solicitud: FacturaSolicitud = {
      numero: numero.trim(),
      fecha: fechaValor,
      proveedorId,
      ordenCompra: ordenCompra.trim() || null,
      observacion: observacion.trim() || null,
      ordenesCompraIds: ordenesIds,
      subtotal: Number(subtotalDocumento),
      iva: Number(ivaDocumento),
      total: Number(totalDocumento),
      rowVersion,
      detalles: lineas.map((item) => ({
        construccionId: item.construccionId,
        insumoId: item.insumoId,
        unidadMedidaId: item.unidadMedidaId,
        cantidad: item.cantidad,
        precio: item.precio,
        descripcion: item.descripcion,
        ordenCompraDetalleId: item.ordenCompraDetalleId,
      })),
    }
    setGuardando(true)
    try {
      if (editando) {
        await cliente.put(`/api/facturas/${facturaId}`, solicitud)
      } else {
        const { data } = await cliente.post<Factura>('/api/facturas', solicitud)
        await Swal.fire({ icon: 'success', title: 'Factura registrada', text: `Factura ${data.numero}` })
        navegar(`/facturas/${data.id}`)
        return
      }

      await Swal.fire({ icon: 'success', title: 'Factura guardada' })
      await factura.refetch()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo guardar', text: mensajeError(error) })
    } finally {
      setGuardando(false)
    }
  }

  async function decidir(accion: 'aprobar' | 'rechazar') {
    const aprobar = accion === 'aprobar'
    const pedido = await Swal.fire({
      title: aprobar ? 'Aprobar con diferencias' : 'Rechazar factura',
      input: 'textarea',
      inputLabel: aprobar ? 'Justificación' : 'Motivo',
      inputAttributes: { maxlength: '500' },
      showCancelButton: true,
      confirmButtonText: aprobar ? 'Aprobar' : 'Rechazar',
      cancelButtonText: 'Cancelar',
    })
    const texto = typeof pedido.value === 'string' ? pedido.value.trim() : ''
    if (!pedido.isConfirmed || texto.length === 0) {
      return
    }

    setGuardando(true)
    try {
      await cliente.post(`/api/facturas/${facturaId}/${accion}`, aprobar ? { justificacion: texto } : { motivo: texto })
      await factura.refetch()
      await Swal.fire({ icon: 'success', title: aprobar ? 'Factura aprobada' : 'Factura rechazada' })
    } catch (error) {
      await Swal.fire({
        icon: 'error',
        title: aprobar ? 'No se pudo aprobar' : 'No se pudo rechazar',
        text: textoErrorAprobacion(error) ?? mensajeError(error),
      })
    } finally {
      setGuardando(false)
    }
  }

  async function registrarNota(solicitud: SolicitudNotaCredito) {
    setGuardando(true)
    setErrorSoporte(null)
    try {
      await cliente.post(`/api/facturas/${facturaId}/notas-credito`, solicitud)
      const actualizada = await factura.refetch()
      await consultas.invalidateQueries({ queryKey: ['facturas'] })
      await consultas.invalidateQueries({ queryKey: ['notas-credito', facturaId] })
      setCicloSoporte((valor) => valor + 1)
      const texto = etiquetaEstadoFactura(
        actualizada.data?.estado,
        actualizada.data?.soporteRechazo,
        actualizada.data?.notaCreditoTotalSobreAprobada,
      )
      await Swal.fire({ icon: 'success', title: 'Nota crédito registrada', text: `La factura quedó en ${texto}.` })
    } catch (error) {
      setErrorSoporte(mensajeNotaCredito(error) ?? mensajeError(error))
    } finally {
      setGuardando(false)
    }
  }

  async function marcarReemplazo(facturaNuevaId: number) {
    setGuardando(true)
    setErrorSoporte(null)
    try {
      await cliente.post(`/api/facturas/${facturaId}/reemplazar`, { facturaNuevaId })
      const actualizada = await factura.refetch()
      await consultas.invalidateQueries({ queryKey: ['facturas'] })
      setCicloSoporte((valor) => valor + 1)
      const texto = etiquetaEstadoFactura(actualizada.data?.estado, actualizada.data?.soporteRechazo)
      await Swal.fire({ icon: 'success', title: 'Factura reemplazada', text: `La factura quedó en ${texto}.` })
    } catch (error) {
      setErrorSoporte(mensajeNotaCredito(error) ?? mensajeError(error))
    } finally {
      setGuardando(false)
    }
  }

  if (editando && factura.isPending) {
    return <p>Cargando factura…</p>
  }

  if (editando && factura.isError) {
    return (
      <section>
        <p><Link to="/facturas">Volver a facturas</Link></p>
        <p>{mensajeError(factura.error)}</p>
      </section>
    )
  }

  return (
    <section>
      <p className="mb-2"><Link to="/facturas">Volver a facturas</Link></p>
      <h1>{editando ? `Factura ${numero || factura.data?.numero}` : 'Nueva factura de materiales'}</h1>
      <div className="catalogo-panel">
        <Row className="g-3">
          <Col md={3}>
            <Form.Group controlId="factura-numero">
              <Form.Label>N° Factura</Form.Label>
              <Form.Control value={numero} maxLength={30} disabled={soloLectura} onChange={(evento) => setNumero(evento.target.value)} />
            </Form.Group>
          </Col>
          <Col md={3}>
            <Form.Group controlId="factura-fecha">
              <Form.Label>Fecha</Form.Label>
              <Form.Control type="date" value={fechaValor} disabled={soloLectura} onChange={(evento) => setFechaValor(evento.target.value)} />
            </Form.Group>
          </Col>
          <Col md={3}>
            <Selector id="factura-proveedor" etiqueta="Proveedor" valor={proveedorId} opciones={proveedores.data} campo="nombre" deshabilitado={soloLectura} alCambiar={setProveedorId} />
          </Col>
          <Col md={3}>
            <Form.Group controlId="factura-orden">
              <Form.Label>Órdenes de compra</Form.Label>
              <Form.Select
                multiple
                value={ordenesIds.map(String)}
                disabled={soloLectura}
                onChange={(evento) => setOrdenesIds(Array.from(evento.target.selectedOptions).map((opcion) => Number(opcion.value)))}
              >
                {(ordenesProveedor.data ?? []).map((orden) => (
                  <option key={orden.id} value={orden.id}>{orden.numeroTexto} · {orden.estado}</option>
                ))}
              </Form.Select>
              {ordenCompra && <Form.Text>Referencia anterior: {ordenCompra}</Form.Text>}
            </Form.Group>
          </Col>
          <Col md={2}>
            <Form.Group controlId="factura-subtotal">
              <Form.Label>Subtotal</Form.Label>
              <Form.Control value={subtotalDocumento} disabled={soloLectura} onChange={(evento) => setSubtotalDocumento(evento.target.value)} />
            </Form.Group>
          </Col>
          <Col md={2}>
            <Form.Group controlId="factura-iva">
              <Form.Label>IVA</Form.Label>
              <Form.Control value={ivaDocumento} disabled={soloLectura} onChange={(evento) => setIvaDocumento(evento.target.value)} />
            </Form.Group>
          </Col>
          <Col md={2}>
            <Form.Group controlId="factura-total-doc">
              <Form.Label>Total</Form.Label>
              <Form.Control value={totalDocumento} disabled={soloLectura} onChange={(evento) => setTotalDocumento(evento.target.value)} />
            </Form.Group>
          </Col>
        </Row>
      </div>
      {!soloLectura && (
        <div className="catalogo-panel mt-3">
          <Row className="g-3">
            <Col md={4}>
              <Selector id="linea-construccion" etiqueta="Construcción" valor={Number(linea.construccionId)} opciones={construcciones.data} campo="descripcion" alCambiar={(valor) => setLinea({ ...linea, construccionId: String(valor) })} />
            </Col>
            <Col md={4}>
              <Selector id="linea-insumo" etiqueta="Insumo" valor={Number(linea.insumoId)} opciones={opcionesInsumo} campo="descripcion" alCambiar={elegirInsumo} />
            </Col>
            <Col md={4}>
              <Form.Group controlId="linea-unidad">
                <Form.Label>Unidad</Form.Label>
                <Form.Control value={insumoElegido?.unidad ?? ''} disabled readOnly />
              </Form.Group>
            </Col>
            <Col md={3}>
              <Form.Group controlId="linea-cantidad">
                <Form.Label>Cantidad</Form.Label>
                <Form.Control value={linea.cantidad} inputMode="decimal" onChange={(evento) => setLinea({ ...linea, cantidad: evento.target.value })} />
              </Form.Group>
            </Col>
            <Col md={3}>
              <Form.Group controlId="linea-precio">
                <Form.Label>Precio</Form.Label>
                <Form.Control value={linea.precio} inputMode="decimal" onChange={(evento) => setLinea({ ...linea, precio: evento.target.value })} />
              </Form.Group>
            </Col>
            <Col md={6}>
              <Form.Group controlId="linea-descripcion">
                <Form.Label>Descripción</Form.Label>
                <Form.Control value={linea.descripcion} maxLength={500} onChange={(evento) => setLinea({ ...linea, descripcion: evento.target.value })} />
              </Form.Group>
            </Col>
          </Row>
          <Button type="button" className="mt-3" onClick={agregarLinea}>Agregar material</Button>
        </div>
      )}
      <div className="catalogo-panel mt-3">
        {lineas.length === 0 ? <p>No hay materiales.</p> : (
          <Table hover size="sm" className="mb-0">
            <thead>
              <tr>
                <th>Construcción</th>
                <th>Insumo</th>
                <th>UM</th>
                <th className="text-end">Cantidad</th>
                <th className="text-end">Precio</th>
                <th>Descripción</th>
                <th className="text-end">Subtotal</th>
                <th>Cruce</th>
                {!soloLectura && <th />}
              </tr>
            </thead>
            <tbody>
              {lineas.map((item) => (
                <tr key={item.clave}>
                  <td>{item.construccion}</td>
                  <td>{item.insumo}</td>
                  <td>{item.unidad}</td>
                  <td className="text-end">{item.cantidad}</td>
                  <td className="text-end">{dinero(item.precio, 2)}</td>
                  <td>{item.descripcion}</td>
                  <td className="text-end">{dinero(item.cantidad * item.precio, 2)}</td>
                  <td>{textoCruce(item.resultadoCruce)}</td>
                  {!soloLectura && (
                    <td>
                      <Button type="button" size="sm" variant="outline-danger" onClick={() => setLineas(lineas.filter((actual) => actual.clave !== item.clave))}>
                        Quitar
                      </Button>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </Table>
        )}
        {editando && factura.data && (
          <BloqueSoporteRechazo
            factura={factura.data}
            administrador={administrador}
            guardando={guardando}
            error={errorSoporte}
            notas={notasCredito.data ?? []}
            candidatas={candidatas.data ?? []}
            cargandoCandidatas={candidatas.isFetching}
            ciclo={cicloSoporte}
            alRegistrar={(solicitud) => void registrarNota(solicitud)}
            alReemplazar={(idNueva) => void marcarReemplazo(idNueva)}
            alAbrirReemplazo={() => setPedirReemplazo(true)}
            alLimpiarError={() => setErrorSoporte(null)}
          />
        )}
        {editando && factura.data && (
          <PanelAprobacionFactura
            factura={factura.data}
            administrador={administrador}
            guardando={guardando}
            alAprobar={() => void decidir('aprobar')}
            alRechazar={() => void decidir('rechazar')}
          />
        )}
        {toleranciaAplicada ? <p className="mb-1">{toleranciaAplicada}</p> : null}
        <p className="total-acta">
          Estado: {etiquetaEstadoFactura(editando ? factura.data?.estado ?? estadoFactura : estadoFactura, factura.data?.soporteRechazo, factura.data?.notaCreditoTotalSobreAprobada)} · Suma de líneas: {dinero(total, 2)} · Diferencia contra el subtotal:{' '}
          <span className={Math.abs(total - (Number(subtotalDocumento) || 0)) > (parametros.data?.find((item) => item.clave === 'ToleranciaRedondeo')?.valor ?? 100) ? 'text-danger' : undefined}>
            {dinero(total - (Number(subtotalDocumento) || 0), 2)}
          </span>
        </p>
      </div>
      <div className="catalogo-panel mt-3">
        <Form.Group controlId="factura-comentario">
          <Form.Label>Comentarios</Form.Label>
          <Form.Control as="textarea" rows={3} maxLength={1000} value={observacion} disabled={soloLectura} onChange={(evento) => setObservacion(evento.target.value)} />
        </Form.Group>
        <div className="catalogo-acciones mt-3">
          {administrador && (
            <Button type="button" disabled={guardando} onClick={() => void guardar()}>
              {editando ? 'Guardar' : 'Registrar'}
            </Button>
          )}
          <Button type="button" variant="outline-secondary" onClick={() => navegar('/facturas')}>Cancelar</Button>
          {editando && (
            <Button type="button" variant="outline-primary" onClick={() => void abrirPdf(facturaId)}>Imprimir</Button>
          )}
        </div>
      </div>
    </section>
  )
}

function lineaVacia() {
  return { construccionId: '', insumoId: '', unidadMedidaId: '', cantidad: '', precio: '0', descripcion: '' }
}

async function facturasParaReemplazo(
  idFactura: number,
  idProveedor: number,
  ordenes: number[],
  ordenCompraTexto: string,
): Promise<CandidataReemplazo[]> {
  const items = await listarTodo<FacturaResumen>('/api/facturas', { proveedorId: idProveedor })
  if (ordenes.length === 0) {
    return candidatasReemplazo(idFactura, ordenes, ordenCompraTexto, items)
  }

  const conOrdenes = await Promise.all(items.filter((item) => item.id !== idFactura).map(async (item) => {
    const { data } = await cliente.get<Factura>(`/api/facturas/${item.id}`)
    return {
      id: data.id,
      numero: data.numero,
      ordenCompra: data.ordenCompra,
      ordenesCompraIds: data.ordenesCompraIds ?? [],
    }
  }))
  return candidatasReemplazo(idFactura, ordenes, ordenCompraTexto, conOrdenes)
}

async function abrirPdf(id: number) {
  const { data } = await cliente.get<Blob>(`/api/facturas/${id}/pdf`, { responseType: 'blob' })
  const url = URL.createObjectURL(new Blob([data], { type: 'application/pdf' }))
  window.open(url, '_blank', 'noopener')
  window.setTimeout(() => URL.revokeObjectURL(url), 60_000)
}
