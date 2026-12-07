import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Button, Col, Form, Row, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { cliente, mensajeError } from '../api/cliente'
import { dinero, fecha } from '../actas/formato'
import { useCatalogo } from '../actas/useCatalogo'
import { useSesion } from '../auth/contextoSesion'
import { esAdministrador } from '../auth/perfiles'
import type { ItemPresupuestoActa } from '../api/actas'
import { errorItemPresupuesto, lineasConErrorEmision, obraTieneItems } from '../actas/itemPresupuesto'
import { NombreParametro } from '../compras/controlesAprobacionFactura'
import {
  ayudaParametroCompras,
  claveToleranciaValor,
  ordenarParametrosCompras,
  validarValorParametroCompras,
} from '../compras/toleranciaPrecio'
import { claveUmbral } from '../compras/aprobacionFactura'
import { columnasRecepcion, exigeMotivoPrecio, textoCruce } from '../compras/reglas'

type OrdenResumen = {
  id: number
  numeroTexto: string
  proveedor: string
  construccion: string
  fecha: string
  estado: string
  total: number | null
  porcentajeRecibido: number
}

type LineaOrden = {
  id: number
  insumoId: number
  descripcion: string
  cantidad: number
  precioLista: number | null
  precioPactado: number | null
  motivoPrecio: string | null
  subtotal: number | null
  precioListaCambio: boolean
  presupuestoItemId: number | null
  noPresupuestado: boolean
  motivoNoPresupuestado: string | null
}

type Orden = {
  id: number
  numeroTexto: string
  proveedorId: number
  construccionId: number
  fecha: string
  fechaEntrega: string | null
  lugarEntrega: string | null
  observacion: string | null
  estado: string
  total: number | null
  rowVersion: string
  detalles: LineaOrden[]
}

type LineaBorrador = {
  clave: string
  insumoId: number
  descripcion: string
  cantidad: number
  precioLista: number | null
  precioPactado: number
  motivoPrecio: string
  presupuestoItemId: string
  noPresupuestado: boolean
  motivoNoPresupuestado: string
}

export function ListadoOrdenesCompra() {
  const { sesion } = useSesion()
  const [proveedorId, setProveedorId] = useState(0)
  const proveedores = useCatalogo('proveedores')
  const lista = useQuery({
    queryKey: ['ordenes-compra', proveedorId],
    queryFn: async () =>
      (await cliente.get<{ items: OrdenResumen[] }>('/api/ordenes-compra', {
        params: { proveedorId: proveedorId || undefined, tamano: 50 },
      })).data,
  })
  return (
    <section>
      <div className="d-flex justify-content-between align-items-center mb-3">
        <h1 className="mb-0">Órdenes de compra</h1>
        {esAdministrador(sesion?.tipoUsuario) && (
          <Link className="btn btn-primary" to="/compras/ordenes/nueva">Nueva orden</Link>
        )}
      </div>
      <Form.Select className="mb-3" value={proveedorId} onChange={(evento) => setProveedorId(Number(evento.target.value))}>
        <option value={0}>Todos los proveedores</option>
        {(proveedores.data ?? []).map((item) => (
          <option key={item.id} value={item.id}>{String(item.descripcion ?? item.nombre ?? item.id)}</option>
        ))}
      </Form.Select>
      <Table hover size="sm" className="catalogo-tabla">
        <thead>
          <tr>
            <th>Número</th><th>Proveedor</th><th>Obra</th><th>Fecha</th><th>Estado</th>
            {esAdministrador(sesion?.tipoUsuario) && <th className="text-end">Total</th>}
            <th className="text-end">% recibido</th>
          </tr>
        </thead>
        <tbody>
          {(lista.data?.items ?? []).map((orden) => (
            <tr key={orden.id}>
              <td><Link to={`/compras/ordenes/${orden.id}`}>{orden.numeroTexto}</Link></td>
              <td>{orden.proveedor}</td>
              <td>{orden.construccion}</td>
              <td>{fecha(orden.fecha)}</td>
              <td>{orden.estado}</td>
              {esAdministrador(sesion?.tipoUsuario) && <td className="text-end">{orden.total == null ? '' : dinero(orden.total)}</td>}
              <td className="text-end">{orden.porcentajeRecibido} %</td>
            </tr>
          ))}
        </tbody>
      </Table>
    </section>
  )
}

export function EditorOrdenCompra() {
  const { id } = useParams()
  const ordenId = Number(id)
  const editando = Number.isInteger(ordenId) && ordenId > 0
  const navegar = useNavigate()
  const proveedores = useCatalogo('proveedores')
  const obras = useCatalogo('construcciones')
  const [proveedorId, setProveedorId] = useState(0)
  const [obraId, setObraId] = useState(0)
  const [fechaValor, setFechaValor] = useState(new Date().toISOString().slice(0, 10))
  const [lugar, setLugar] = useState('')
  const [lineas, setLineas] = useState<LineaBorrador[]>([])
  const [insumoId, setInsumoId] = useState(0)
  const [cantidad, setCantidad] = useState('1')
  const [precio, setPrecio] = useState('0')
  const [motivo, setMotivo] = useState('')
  const [itemId, setItemId] = useState('')
  const [noPresupuestado, setNoPresupuestado] = useState(false)
  const [motivoNoPresupuestado, setMotivoNoPresupuestado] = useState('')
  const [erroresLinea, setErroresLinea] = useState<Record<string, string>>({})
  const [precioLista, setPrecioLista] = useState<number | null>(null)
  const [rowVersion, setRowVersion] = useState<string | null>(null)
  const [estado, setEstado] = useState('Borrador')
  const orden = useQuery({
    queryKey: ['orden-compra', ordenId],
    enabled: editando,
    queryFn: async () => (await cliente.get<Orden>(`/api/ordenes-compra/${ordenId}`)).data,
  })
  const itemsPresupuesto = useQuery({
    queryKey: ['presupuesto-items-acta', obraId],
    enabled: obraId > 0,
    queryFn: async () => (await cliente.get<ItemPresupuestoActa[]>(`/api/presupuestos/items-acta?construccionId=${obraId}`)).data,
  })
  const materiales = useQuery({
    queryKey: ['materiales-oc', proveedorId],
    enabled: proveedorId > 0,
    queryFn: async () => (await cliente.get<{ id: number; descripcion: string; precio: number }[]>(`/api/proveedores/${proveedorId}/materiales`)).data,
  })
  useEffect(() => {
    const cargada = orden.data
    if (!cargada) return
    setProveedorId(cargada.proveedorId)
    setObraId(cargada.construccionId)
    setFechaValor(cargada.fecha.slice(0, 10))
    setLugar(cargada.lugarEntrega ?? '')
    setRowVersion(cargada.rowVersion)
    setEstado(cargada.estado)
    setLineas(cargada.detalles.map((linea) => ({
      clave: String(linea.id),
      insumoId: linea.insumoId,
      descripcion: linea.descripcion,
      cantidad: linea.cantidad,
      precioLista: linea.precioLista,
      precioPactado: linea.precioPactado ?? 0,
      motivoPrecio: linea.motivoPrecio ?? '',
      presupuestoItemId: linea.presupuestoItemId ? String(linea.presupuestoItemId) : '',
      noPresupuestado: linea.noPresupuestado,
      motivoNoPresupuestado: linea.motivoNoPresupuestado ?? '',
    })))
  }, [orden.data])
  const bloqueada = editando && estado !== 'Borrador'

  function agregar() {
    const material = (materiales.data ?? []).find((item) => item.id === insumoId)
    const cantidadNumero = Number(cantidad)
    const precioNumero = Number(precio)
    if (!material || cantidadNumero <= 0 || !exigeMotivoPrecio(precioLista, precioNumero, motivo)) {
      void Swal.fire({ icon: 'warning', title: 'Falta el motivo del precio', text: 'Indique por qué el precio pactado difiere de la lista.' })
      return
    }
    setLineas((actuales) => [...actuales, {
      clave: crypto.randomUUID(),
      insumoId,
      descripcion: material.descripcion,
      cantidad: cantidadNumero,
      precioLista,
      precioPactado: precioNumero,
      motivoPrecio: motivo,
      presupuestoItemId: noPresupuestado ? '' : itemId,
      noPresupuestado,
      motivoNoPresupuestado: noPresupuestado ? motivoNoPresupuestado : '',
    }])
    setItemId('')
    setNoPresupuestado(false)
    setMotivoNoPresupuestado('')
  }

  async function guardar() {
    const cuerpo = {
      proveedorId,
      construccionId: obraId,
      fecha: fechaValor,
      lugarEntrega: lugar || null,
      rowVersion,
      detalles: lineas.map((linea) => ({
        insumoId: linea.insumoId,
        cantidad: linea.cantidad,
        precioPactado: linea.precioPactado,
        motivoPrecio: linea.motivoPrecio || null,
        descripcion: linea.descripcion,
        presupuestoItemId: Number(linea.presupuestoItemId) > 0 ? Number(linea.presupuestoItemId) : null,
        noPresupuestado: Number(linea.presupuestoItemId) > 0 ? false : linea.noPresupuestado,
        motivoNoPresupuestado: Number(linea.presupuestoItemId) > 0 || !linea.noPresupuestado ? null : linea.motivoNoPresupuestado.trim() || null,
      })),
    }
    try {
      const respuesta = editando
        ? await cliente.put<Orden>(`/api/ordenes-compra/${ordenId}`, cuerpo)
        : await cliente.post<Orden>('/api/ordenes-compra', cuerpo)
      navegar(`/compras/ordenes/${respuesta.data.id}`)
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo guardar', text: mensajeError(error) })
    }
  }

  async function accion(ruta: string, motivoAccion?: string) {
    if (ruta === 'emitir') {
      const tieneItems = obraTieneItems(itemsPresupuesto.data)
      const locales = Object.fromEntries(
        lineas.flatMap((linea) => {
          const error = errorItemPresupuesto(tieneItems, linea)
          return error ? [[linea.clave, error]] : []
        }),
      )
      if (Object.keys(locales).length > 0) {
        setErroresLinea(locales)
        await Swal.fire({ icon: 'warning', title: 'No se pudo emitir', text: Object.values(locales)[0] })
        return
      }
    }

    try {
      await cliente.post(`/api/ordenes-compra/${ordenId}/${ruta}`, motivoAccion == null ? {} : { motivo: motivoAccion })
      setErroresLinea({})
      await orden.refetch()
    } catch (error) {
      const texto = mensajeError(error)
      if (ruta === 'emitir') {
        setErroresLinea(Object.fromEntries(lineasConErrorEmision(texto, lineas).map((clave) => [clave, texto])))
      }
      await Swal.fire({ icon: 'error', title: 'No se pudo completar', text: texto })
    }
  }

  return (
    <section>
      <h1>{editando ? orden.data?.numeroTexto ?? 'Orden' : 'Nueva orden'}</h1>
      <p>Estado: {estado}</p>
      <Row className="g-3 mb-3">
        <Col md={4}>
          <Form.Label>Proveedor</Form.Label>
          <Form.Select disabled={bloqueada} value={proveedorId} onChange={(evento) => setProveedorId(Number(evento.target.value))}>
            <option value={0}>Seleccione</option>
            {(proveedores.data ?? []).map((item) => <option key={item.id} value={item.id}>{String(item.descripcion ?? item.nombre)}</option>)}
          </Form.Select>
        </Col>
        <Col md={4}>
          <Form.Label>Obra</Form.Label>
          <Form.Select disabled={bloqueada} value={obraId} onChange={(evento) => {
            setObraId(Number(evento.target.value))
            setItemId('')
            setNoPresupuestado(false)
            setMotivoNoPresupuestado('')
            setErroresLinea({})
          }}>
            <option value={0}>Seleccione</option>
            {(obras.data ?? []).map((item) => <option key={item.id} value={item.id}>{String(item.descripcion)}</option>)}
          </Form.Select>
        </Col>
        <Col md={2}>
          <Form.Label>Fecha</Form.Label>
          <Form.Control type="date" disabled={bloqueada} value={fechaValor} onChange={(evento) => setFechaValor(evento.target.value)} />
        </Col>
      </Row>
      {!bloqueada && (
        <Row className="g-2 mb-3">
          <Col md={4}>
            <Form.Select value={insumoId} onChange={(evento) => {
              const idElegido = Number(evento.target.value)
              const material = (materiales.data ?? []).find((item) => item.id === idElegido)
              setInsumoId(idElegido)
              setPrecioLista(material?.precio ?? null)
              setPrecio(String(material?.precio ?? 0))
            }}>
              <option value={0}>Insumo del proveedor</option>
              {(materiales.data ?? []).map((item) => <option key={item.id} value={item.id}>{item.descripcion}</option>)}
            </Form.Select>
          </Col>
          <Col md={2}><Form.Control value={cantidad} onChange={(evento) => setCantidad(evento.target.value)} placeholder="Cantidad" /></Col>
          <Col md={2}><Form.Control value={precio} onChange={(evento) => setPrecio(evento.target.value)} placeholder="Precio pactado" /></Col>
          <Col md={3}><Form.Control value={motivo} onChange={(evento) => setMotivo(evento.target.value)} placeholder="Motivo si difiere" /></Col>
          <Col md={1}><Button type="button" onClick={agregar}>+</Button></Col>
          {obraTieneItems(itemsPresupuesto.data) && (
            <>
              <Col md={4}>
                <Form.Select value={noPresupuestado ? '' : itemId} disabled={noPresupuestado} onChange={(evento) => setItemId(evento.target.value)}>
                  <option value="">Ítem de presupuesto</option>
                  {(itemsPresupuesto.data ?? []).map((item) => (
                    <option key={item.id} value={item.id}>{item.codigo} · {item.descripcion}</option>
                  ))}
                </Form.Select>
              </Col>
              <Col md={3}>
                <Form.Check id="oc-no-presupuestado" className="mt-2" label="No presupuestado" checked={noPresupuestado} onChange={(evento) => {
                  setNoPresupuestado(evento.target.checked)
                  if (evento.target.checked) setItemId('')
                  else setMotivoNoPresupuestado('')
                }} />
              </Col>
              {noPresupuestado && (
                <Col md={5}>
                  <Form.Control value={motivoNoPresupuestado} maxLength={300} placeholder="Motivo (10 a 300)" onChange={(evento) => setMotivoNoPresupuestado(evento.target.value)} />
                </Col>
              )}
            </>
          )}
        </Row>
      )}
      {lineas.some((linea) => linea.precioLista != null && orden.data?.detalles.some((detalle) => detalle.insumoId === linea.insumoId && detalle.precioListaCambio)) && (
        <p>El precio de lista cambió. Guarde de nuevo la línea para tomarlo.</p>
      )}
      <Table size="sm">
        <thead><tr><th>Descripción</th><th>Cantidad</th><th>Lista</th><th>Pactado</th><th>Motivo</th></tr></thead>
        <tbody>
          {lineas.map((linea) => (
            <tr key={linea.clave} className={erroresLinea[linea.clave] ? 'table-warning' : undefined}>
              <td>
                {linea.descripcion}
                {linea.noPresupuestado && <span className="badge text-bg-warning ms-1" title={linea.motivoNoPresupuestado}>No presupuestado</span>}
                {erroresLinea[linea.clave] && <div className="text-danger">{erroresLinea[linea.clave]}</div>}
              </td>
              <td>{linea.cantidad}</td>
              <td>{linea.precioLista ?? '—'}</td>
              <td>{linea.precioPactado}</td>
              <td>{linea.motivoPrecio}</td>
            </tr>
          ))}
        </tbody>
      </Table>
      <div className="d-flex gap-2">
        {!bloqueada && <Button type="button" onClick={() => void guardar()}>Guardar</Button>}
        {editando && estado === 'Borrador' && <Button type="button" onClick={() => void accion('emitir')}>Emitir</Button>}
        {editando && <Button type="button" variant="outline-danger" onClick={() => void accion('anular', 'Anulada por el administrador')}>Anular</Button>}
        {editando && estado === 'RecibidaParcial' && <Button type="button" onClick={() => void accion('cerrar', 'El saldo no llegará')}>Cerrar</Button>}
        {editando && <a className="btn btn-outline-secondary" href={`/api/ordenes-compra/${ordenId}/pdf`}>PDF</a>}
      </div>
    </section>
  )
}

export function PendientesRecepcion() {
  const lista = useQuery({
    queryKey: ['pendientes-recepcion'],
    queryFn: async () => (await cliente.get<{ id: number; numeroTexto: string; proveedor: string; construccion: string; porRecibir: number }[]>('/api/ordenes-compra/pendientes-recepcion')).data,
  })
  return (
    <section>
      <h1>Recepciones</h1>
      <Table size="sm">
        <thead>
          <tr>{columnasRecepcion(false).slice(0, 1).map(() => null)}<th>Orden</th><th>Proveedor</th><th>Obra</th><th>Por recibir</th></tr>
        </thead>
        <tbody>
          {(lista.data ?? []).map((orden) => (
            <tr key={orden.id}>
              <td><Link to={`/compras/recepciones/${orden.id}`}>{orden.numeroTexto}</Link></td>
              <td>{orden.proveedor}</td>
              <td>{orden.construccion}</td>
              <td>{orden.porRecibir}</td>
            </tr>
          ))}
        </tbody>
      </Table>
    </section>
  )
}

export function TomaRecepcion() {
  const { ordenId } = useParams()
  const navegar = useNavigate()
  const [numero, setNumero] = useState('')
  const [fechaSoporte, setFechaSoporte] = useState(new Date().toISOString().slice(0, 10))
  const [cantidades, setCantidades] = useState<Record<number, string>>({})
  const saldos = useQuery({
    queryKey: ['saldos', ordenId],
    queryFn: async () => (await cliente.get<{ ordenCompraDetalleId: number; insumoId: number; descripcion: string; pedido: number; conforme: number; porRecibir: number }[]>(`/api/ordenes-compra/${ordenId}/saldos`)).data,
  })
  async function confirmar() {
    const detalles = (saldos.data ?? [])
      .map((linea) => ({
        ordenCompraDetalleId: linea.ordenCompraDetalleId,
        insumoId: linea.insumoId,
        cantidadConforme: Number(cantidades[linea.ordenCompraDetalleId] || 0),
        cantidadRechazada: 0,
        motivoRechazo: 0,
      }))
      .filter((linea) => linea.cantidadConforme > 0)
    try {
      const datos = JSON.stringify({
        tipoSoporte: 1,
        numeroSoporte: numero,
        fechaSoporte,
        idCliente: crypto.randomUUID(),
        detalles,
      })
      const cuerpo = new FormData()
      cuerpo.append('datos', datos)
      await cliente.post(`/api/ordenes-compra/${ordenId}/recepciones`, cuerpo)
      navegar('/compras/recepciones')
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo registrar', text: mensajeError(error) })
    }
  }
  return (
    <section>
      <h1>Tomar recepción</h1>
      <Row className="g-2 mb-3">
        <Col md={3}><Form.Control placeholder="Número de soporte" value={numero} onChange={(evento) => setNumero(evento.target.value)} /></Col>
        <Col md={3}><Form.Control type="date" value={fechaSoporte} onChange={(evento) => setFechaSoporte(evento.target.value)} /></Col>
      </Row>
      <Table size="sm">
        <thead><tr>{columnasRecepcion(false).map((columna) => <th key={columna}>{columna}</th>)}</tr></thead>
        <tbody>
          {(saldos.data ?? []).map((linea) => (
            <tr key={linea.ordenCompraDetalleId}>
              <td>{linea.pedido}</td>
              <td>{linea.conforme}</td>
              <td>{linea.porRecibir}</td>
              <td><Form.Control value={cantidades[linea.ordenCompraDetalleId] ?? ''} onChange={(evento) => setCantidades((actual) => ({ ...actual, [linea.ordenCompraDetalleId]: evento.target.value }))} /></td>
              <td>0</td>
              <td />
            </tr>
          ))}
        </tbody>
      </Table>
      <Button type="button" onClick={() => void confirmar()}>Confirmar</Button>
    </section>
  )
}

export function ParametrosCompras() {
  const lista = useQuery({
    queryKey: ['parametros-compras'],
    queryFn: async () => (await cliente.get<{ clave: string; valor: number; descripcion: string; modificadoPor: string | null; modificadoEn: string | null; rowVersion: string }[]>('/api/parametros/compras')).data,
  })
  const [valores, setValores] = useState<Record<string, string>>({})
  async function guardar(clave: string, rowVersion: string) {
    const texto = valores[clave] ?? ''
    const validacion = validarValorParametroCompras(clave, texto)
    if (validacion) {
      await Swal.fire({ icon: 'warning', title: 'Valor no válido', text: validacion })
      return
    }

    try {
      await cliente.put(`/api/parametros/compras/${clave}`, { valor: Number(texto), rowVersion })
      await lista.refetch()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo guardar', text: mensajeError(error) })
    }
  }

  const filas = ordenarParametrosCompras(lista.data ?? [])
  return (
    <section>
      <h1>Parámetros de compras</h1>
      <Table size="sm">
        <thead><tr><th>Clave</th><th>Descripción</th><th>Valor</th><th>Última modificación</th><th /></tr></thead>
        <tbody>
          {filas.map((fila) => {
            const ayuda = ayudaParametroCompras(fila.clave)
            return (
            <tr key={fila.clave}>
              <td><NombreParametro clave={fila.clave} /></td>
              <td>
                {fila.descripcion}
                {ayuda ? <Form.Text muted>{ayuda}</Form.Text> : null}
              </td>
              <td>
                <Form.Control
                  id={fila.clave === claveUmbral ? 'parametro-umbral' : fila.clave === claveToleranciaValor ? 'parametro-tolerancia-valor' : undefined}
                  aria-label={fila.clave === claveUmbral ? 'Umbral de aprobación de diferencias ($)' : fila.clave}
                  value={valores[fila.clave] ?? String(fila.valor)}
                  onChange={(evento) => setValores((actual) => ({ ...actual, [fila.clave]: evento.target.value }))}
                />
              </td>
              <td>{fila.modificadoPor ?? ''} {fila.modificadoEn ? fecha(fila.modificadoEn) : ''}</td>
              <td><Button type="button" size="sm" onClick={() => void guardar(fila.clave, fila.rowVersion)}>Guardar</Button></td>
            </tr>
            )
          })}
        </tbody>
      </Table>
    </section>
  )
}

export function ListasPrecio() {
  const proveedores = useCatalogo('proveedores')
  const [proveedorId, setProveedorId] = useState(0)
  const listas = useQuery({
    queryKey: ['listas-precio', proveedorId],
    enabled: proveedorId > 0,
    queryFn: async () => (await cliente.get<{ id: number; vigenteDesde: string; archivo: string; productosNuevos: number; preciosCambiados: number }[]>(`/api/proveedores/${proveedorId}/listas-precio`)).data,
  })
  return (
    <section>
      <h1>Listas de precios</h1>
      <p>El cargue del Excel sigue en Cargue de productos. Aquí queda el historial.</p>
      <Form.Select className="mb-3" value={proveedorId} onChange={(evento) => setProveedorId(Number(evento.target.value))}>
        <option value={0}>Proveedor</option>
        {(proveedores.data ?? []).map((item) => <option key={item.id} value={item.id}>{String(item.descripcion ?? item.nombre)}</option>)}
      </Form.Select>
      <Table size="sm">
        <thead><tr><th>Vigente desde</th><th>Archivo</th><th>Nuevos</th><th>Precios cambiados</th></tr></thead>
        <tbody>
          {(listas.data ?? []).map((lista) => (
            <tr key={lista.id}><td>{lista.vigenteDesde}</td><td>{lista.archivo}</td><td>{lista.productosNuevos}</td><td>{lista.preciosCambiados}</td></tr>
          ))}
        </tbody>
      </Table>
      <Link to="/admin/cargue-productos">Ir al cargue</Link>
    </section>
  )
}

export function FacturasElectronicas() {
  const lista = useQuery({
    queryKey: ['facturas-electronicas'],
    queryFn: async () => (await cliente.get<{ referencia: string; numero: string | null; proveedor: string | null; total: number | null }[]>('/api/facturas-electronicas/pendientes')).data,
  })
  return (
    <section>
      <h1>Facturas electrónicas</h1>
      <Table size="sm">
        <thead><tr><th>Número</th><th>Proveedor</th><th>Total</th></tr></thead>
        <tbody>
          {(lista.data ?? []).map((factura) => (
            <tr key={factura.referencia}>
              <td><Link to={`/compras/facturas-electronicas/${encodeURIComponent(factura.referencia)}`}>{factura.numero}</Link></td>
              <td>{factura.proveedor}</td>
              <td>{factura.total}</td>
            </tr>
          ))}
        </tbody>
      </Table>
    </section>
  )
}

export function ImportarFacturaElectronica() {
  const { referencia = '' } = useParams()
  const detalle = useQuery({
    queryKey: ['factura-electronica', referencia],
    queryFn: async () => (await cliente.get<{
      numero: string | null
      proveedorId: number | null
      subtotal: number
      iva: number
      total: number
      lineas: { linea: number; descripcion: string | null; cantidad: number; precioUnitario: number; insumoId: number | null }[]
      ordenesSugeridas: number[]
    }>(`/api/facturas-electronicas/${referencia}`)).data,
  })
  async function importar() {
    const data = detalle.data
    if (!data) return
    try {
      await cliente.post(`/api/facturas-electronicas/${referencia}/importar`, {
        ordenesCompraIds: data.ordenesSugeridas,
        lineas: data.lineas.map((linea) => ({
          linea: linea.linea,
          insumoId: linea.insumoId,
          construccionId: 0,
        })),
      })
      await Swal.fire({ icon: 'success', title: 'Factura importada' })
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo importar', text: mensajeError(error) })
    }
  }
  return (
    <section>
      <h1>Importar {detalle.data?.numero}</h1>
      <p>Subtotal {detalle.data?.subtotal} · IVA {detalle.data?.iva} · Total {detalle.data?.total}</p>
      <Table size="sm">
        <thead><tr><th>Descripción</th><th>Cantidad</th><th>Precio</th><th>Cruce</th></tr></thead>
        <tbody>
          {(detalle.data?.lineas ?? []).map((linea) => (
            <tr key={linea.linea}>
              <td>{linea.descripcion}</td>
              <td>{linea.cantidad}</td>
              <td>{linea.precioUnitario}</td>
              <td>{textoCruce(linea.insumoId ? 'Ok' : 'NoPedido')}</td>
            </tr>
          ))}
        </tbody>
      </Table>
      <Button type="button" onClick={() => void importar()}>Importar</Button>
    </section>
  )
}
