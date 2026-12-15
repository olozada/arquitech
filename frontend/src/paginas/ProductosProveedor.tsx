import { useState } from 'react'
import { Navigate } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import axios from 'axios'
import { Button, Form, Modal, Nav, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { dinero, fecha, numero } from '../actas/formato'
import { cliente, mensajeError } from '../api/cliente'
import type { components } from '../api/esquema'
import type { RegistroCatalogo } from '../catalogos/definiciones'
import { esAdministrador } from '../auth/perfiles'
import { useSesion } from '../auth/contextoSesion'
import {
  filtrarProductos,
  mensajeAltaProducto,
  mensajeConflictoCargue,
  textoAccionCargue,
  textoResultadoCargue,
  textoTotalResultante,
} from '../compras/productosProveedor'

type Material = components['schemas']['MaterialAgregadoDto']
type Disponible = components['schemas']['MaterialDisponibleDto']
type VistaCargue = components['schemas']['VistaCargueDto']
type ResultadoCargue = components['schemas']['ResultadoCargueDto']
type ListaPrecio = components['schemas']['ListaPrecioDto']
type Mapeo = components['schemas']['MapeoProductosDto']
type Pestana = 'productos' | 'cargar' | 'historial'
type HistorialPrecio = {
  fecha: string
  precioAnterior: number | null
  precioNuevo: number
  archivo: string
}

const mapeoVacio: Mapeo = {
  hoja: '',
  codigo: '',
  descripcion: '',
  unidad: '',
  precio: '',
  codigoProveedor: '',
}

export function ProductosProveedor() {
  const { sesion } = useSesion()
  const consultas = useQueryClient()
  const [proveedorId, setProveedorId] = useState(0)
  const [pestana, setPestana] = useState<Pestana>('productos')
  const [busqueda, setBusqueda] = useState('')
  const [archivo, setArchivo] = useState<File | null>(null)
  const [vista, setVista] = useState<VistaCargue | null>(null)
  const [mapeo, setMapeo] = useState<Mapeo>(mapeoVacio)
  const [leyendo, setLeyendo] = useState(false)
  const [cargandoArchivo, setCargandoArchivo] = useState(false)
  const [altaAbierta, setAltaAbierta] = useState(false)
  const [insumoId, setInsumoId] = useState(0)
  const [precioAlta, setPrecioAlta] = useState('')
  const [codigoAlta, setCodigoAlta] = useState('')
  const [editando, setEditando] = useState<Material | null>(null)
  const [precioEdicion, setPrecioEdicion] = useState('')
  const [guardandoPrecio, setGuardandoPrecio] = useState(false)
  const [historialId, setHistorialId] = useState<number | null>(null)

  const proveedores = useQuery({
    queryKey: ['catalogo', 'proveedores'],
    queryFn: async () => (await cliente.get<RegistroCatalogo[]>('/api/proveedores')).data,
  })
  const productos = useQuery({
    queryKey: ['proveedor-materiales', proveedorId, 'agregados'],
    enabled: proveedorId > 0,
    queryFn: async () => (await cliente.get<Material[]>(`/api/proveedores/${proveedorId}/materiales`)).data,
  })
  const disponibles = useQuery({
    queryKey: ['proveedor-materiales', proveedorId, 'disponibles'],
    enabled: proveedorId > 0 && altaAbierta,
    queryFn: async () => (await cliente.get<Disponible[]>(`/api/proveedores/${proveedorId}/materiales/disponibles`)).data,
  })
  const listas = useQuery({
    queryKey: ['listas-precio', proveedorId],
    enabled: proveedorId > 0 && pestana === 'historial',
    queryFn: async () => (await cliente.get<ListaPrecio[]>(`/api/proveedores/${proveedorId}/listas-precio`)).data,
  })
  const historial = useQuery({
    queryKey: ['proveedor-materiales', proveedorId, 'historial', historialId],
    enabled: proveedorId > 0 && historialId != null,
    queryFn: async () =>
      (await cliente.get<HistorialPrecio[]>(`/api/proveedores/${proveedorId}/materiales/${historialId}/historial`)).data,
  })

  const agregar = useMutation({
    mutationFn: async (material: { insumoId: number; precio: number; codigoProveedor: string }) => {
      await cliente.post(`/api/proveedores/${proveedorId}/materiales`, [material])
    },
    onSuccess: async () => {
      setAltaAbierta(false)
      setInsumoId(0)
      setPrecioAlta('')
      setCodigoAlta('')
      await refrescar()
      await avisarExito()
    },
    onError: (error) => avisarFallo(error),
  })

  const inactivar = useMutation({
    mutationFn: async (id: number) => {
      await cliente.delete(`/api/proveedores/${proveedorId}/materiales`, { data: [id] })
    },
    onSuccess: async () => {
      await refrescar()
      await avisarExito()
    },
    onError: (error) => avisarFallo(error),
  })

  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/" replace />
  }

  function refrescar() {
    return Promise.all([
      consultas.invalidateQueries({ queryKey: ['proveedor-materiales', proveedorId] }),
      consultas.invalidateQueries({ queryKey: ['listas-precio', proveedorId] }),
    ])
  }

  function cambiarProveedor(valor: string) {
    setProveedorId(Number(valor))
    setBusqueda('')
    setArchivo(null)
    setVista(null)
    setMapeo(mapeoVacio)
    setHistorialId(null)
  }

  function pedirAgregar() {
    if (insumoId <= 0) {
      void avisarTexto('Debe seleccionar materiales.')
      return
    }

    const codigo = codigoAlta.trim()
    if (codigo.length === 0) {
      void avisarTexto('Indique el código del proveedor.')
      return
    }

    const precio = numero(precioAlta) ?? 0
    if (precio <= 0) {
      void avisarTexto('Debe seleccionar valores superiores a cero.')
      return
    }

    agregar.mutate({ insumoId, precio, codigoProveedor: codigo })
  }

  async function pedirInactivar(producto: Material) {
    const confirmacion = await Swal.fire({
      icon: 'warning',
      title: '¿Inactivar este producto?',
      text: producto.descripcion,
      showCancelButton: true,
      confirmButtonText: 'Inactivar',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#d9534f',
      cancelButtonColor: '#6c757d',
    })
    if (confirmacion.isConfirmed) {
      inactivar.mutate(producto.id)
    }
  }

  async function guardarPrecio() {
    if (!editando) {
      return
    }

    const precio = numero(precioEdicion) ?? 0
    if (precio <= 0) {
      await avisarTexto('Debe seleccionar valores superiores a cero.')
      return
    }

    const codigo = editando.codigo.trim()
    if (codigo.length === 0) {
      await avisarTexto('Indique el código del proveedor.')
      return
    }

    setGuardandoPrecio(true)
    try {
      await cliente.delete(`/api/proveedores/${proveedorId}/materiales`, { data: [editando.id] })
      try {
        await cliente.post(`/api/proveedores/${proveedorId}/materiales`, [{
          insumoId: editando.id,
          precio,
          codigoProveedor: codigo,
        }])
      } catch (error) {
        await cliente.post(`/api/proveedores/${proveedorId}/materiales`, [{
          insumoId: editando.id,
          precio: editando.precio,
          codigoProveedor: codigo,
        }]).catch(() => undefined)
        throw error
      }

      setEditando(null)
      await refrescar()
      await avisarExito()
    } catch (error) {
      await avisarFallo(error)
    } finally {
      setGuardandoPrecio(false)
    }
  }

  async function leerArchivo(hoja?: string) {
    if (!archivo) {
      await avisarTexto('Seleccione el archivo del proveedor.')
      return
    }

    const datos = new FormData()
    datos.append('archivo', archivo)
    if (hoja) {
      datos.append('hoja', hoja)
    }
    setLeyendo(true)
    try {
      const respuesta = await cliente.post<VistaCargue>(`/api/proveedores/${proveedorId}/materiales/vista`, datos, { timeout: 300_000 })
      setVista(respuesta.data)
      setMapeo({
        hoja: respuesta.data.hoja,
        codigo: respuesta.data.sugerido.codigo,
        descripcion: respuesta.data.sugerido.descripcion,
        unidad: respuesta.data.sugerido.unidad,
        precio: respuesta.data.sugerido.precio,
        codigoProveedor: respuesta.data.sugerido.codigoProveedor,
      })
    } catch (error) {
      await avisarFallo(error)
    } finally {
      setLeyendo(false)
    }
  }

  async function cargarArchivo() {
    if (!archivo) {
      await avisarTexto('Seleccione el archivo del proveedor.')
      return
    }

    const datos = new FormData()
    datos.append('archivo', archivo)
    datos.append('hoja', mapeo.hoja)
    datos.append('codigo', mapeo.codigo)
    datos.append('descripcion', mapeo.descripcion)
    datos.append('unidad', mapeo.unidad)
    datos.append('precio', mapeo.precio)
    datos.append('codigoProveedor', mapeo.codigoProveedor)
    setCargandoArchivo(true)
    try {
      const respuesta = await cliente.post<ResultadoCargue>(`/api/proveedores/${proveedorId}/materiales/cargar`, datos, { timeout: 300_000 })
      const resultado = respuesta.data
      await refrescar()
      const avisos = resultado.avisos.length > 0 ? ` ${resultado.avisos.join(' ')}` : ''
      await Swal.fire({
        icon: 'success',
        title: 'Cargue listo',
        text: `${textoResultadoCargue(resultado)}${avisos}`,
        confirmButtonColor: '#1abb9c',
      })
    } catch (error) {
      const detalle = axios.isAxiosError(error)
        ? mensajeConflictoCargue(error.response?.status, mensajeError(error))
        : null
      await avisarTexto(detalle ?? mensajeError(error))
    } finally {
      setCargandoArchivo(false)
    }
  }

  const filas = filtrarProductos(productos.data ?? [], busqueda)
  const comparacion = vista?.comparacion ?? []

  return (
    <section>
      <h1>Productos por proveedor</h1>
      <div className="catalogo-panel">
        <Form.Group controlId="proveedor-cargue">
          <Form.Label>Proveedor</Form.Label>
          <Form.Select value={proveedorId || ''} onChange={(evento) => cambiarProveedor(evento.target.value)}>
            <option value="">Seleccione</option>
            {(proveedores.data ?? []).map((proveedor) => (
              <option key={proveedor.id} value={proveedor.id}>
                {String(proveedor.nombre ?? '')}
              </option>
            ))}
          </Form.Select>
        </Form.Group>
      </div>
      {proveedorId === 0 ? (
        <p>Seleccione un proveedor.</p>
      ) : (
        <>
          <Nav
            variant="tabs"
            activeKey={pestana}
            className="mt-3"
            onSelect={(clave) => setPestana(clave === 'cargar' || clave === 'historial' ? clave : 'productos')}
          >
            <Nav.Item><Nav.Link eventKey="productos">Productos</Nav.Link></Nav.Item>
            <Nav.Item><Nav.Link eventKey="cargar">Cargar Excel</Nav.Link></Nav.Item>
            <Nav.Item><Nav.Link eventKey="historial">Historial de cargues</Nav.Link></Nav.Item>
          </Nav>
          {pestana === 'productos' && (
            <section className="catalogo-panel mt-3">
              <div className="d-flex justify-content-between align-items-end gap-3 mb-3">
                <Form.Group controlId="buscar-productos" className="flex-grow-1 mb-0">
                  <Form.Label>Buscar</Form.Label>
                  <Form.Control
                    value={busqueda}
                    placeholder="Código o descripción"
                    onChange={(evento) => setBusqueda(evento.target.value)}
                  />
                </Form.Group>
                <Button type="button" onClick={() => setAltaAbierta(true)}>Agregar</Button>
              </div>
              {productos.isPending && <p>Cargando…</p>}
              {productos.isError && <p>No se pudieron cargar los productos.</p>}
              {productos.isSuccess && productos.data.length === 0 && <p>Este proveedor todavía no tiene productos.</p>}
              {productos.isSuccess && productos.data.length > 0 && filas.length === 0 && <p>Ningún producto coincide con la búsqueda.</p>}
              {filas.length > 0 && (
                <div className="table-responsive">
                  <Table hover className="catalogo-tabla tabla-productos mb-0">
                    <thead>
                      <tr>
                        <th>Código del proveedor</th>
                        <th>Descripción</th>
                        <th>Unidad</th>
                        <th>Precio</th>
                        <th>Fecha del precio</th>
                        <th>Activo</th>
                        <th />
                      </tr>
                    </thead>
                    <tbody>
                      {filas.map((producto) => (
                        <tr key={producto.id}>
                          <td>{producto.codigo}</td>
                          <td>{producto.descripcion}</td>
                          <td>—</td>
                          <td>{dinero(producto.precio, 2)}</td>
                          <td>—</td>
                          <td>Sí</td>
                          <td className="text-nowrap">
                            <Button
                              type="button"
                              size="sm"
                              variant="outline-dark"
                              className="me-1"
                              onClick={() => {
                                setEditando(producto)
                                setPrecioEdicion(String(producto.precio))
                              }}
                            >
                              Editar precio
                            </Button>
                            <Button type="button" size="sm" variant="outline-dark" className="me-1" onClick={() => setHistorialId(producto.id)}>
                              Historial
                            </Button>
                            <Button type="button" size="sm" variant="outline-danger" onClick={() => void pedirInactivar(producto)}>
                              Inactivar
                            </Button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </Table>
                </div>
              )}
            </section>
          )}
          {pestana === 'cargar' && (
            <section className="catalogo-panel mt-3">
              <p>Elija el archivo, la hoja y qué columna es cada dato. Si el archivo trae código, ese código identifica el producto. Si no lo trae, se asigna uno numérico con las primeras letras del proveedor, por ejemplo HOMEC-0001. La hoja y el mapeo quedan guardados para el siguiente cargue de este proveedor.</p>
              <Form.Group className="mb-3" controlId="archivo-productos">
                <Form.Label>Archivo</Form.Label>
                <Form.Control
                  type="file"
                  accept=".xlsx,.xls,.csv,.txt"
                  onChange={(evento) => {
                    const entrada = evento.target as HTMLInputElement
                    setArchivo(entrada.files?.[0] ?? null)
                    setVista(null)
                  }}
                />
              </Form.Group>
              <Button type="button" variant="outline-dark" disabled={leyendo} onClick={() => void leerArchivo()}>
                {leyendo ? 'Leyendo…' : 'Leer columnas'}
              </Button>
              {vista && (
                <div className="mt-3">
                  {vista.hojas.length > 1 && (
                    <Form.Group className="mb-3" controlId="hoja-productos">
                      <Form.Label>Hoja</Form.Label>
                      <Form.Select value={vista.hoja} disabled={leyendo} onChange={(evento) => void leerArchivo(evento.target.value)}>
                        {vista.hojas.map((nombre, indice) => (
                          <option key={`${indice}-${nombre}`} value={nombre}>{indice + 1}. {nombre}</option>
                        ))}
                      </Form.Select>
                    </Form.Group>
                  )}
                  <div className="row g-2">
                    <CampoMapeo titulo="Código" valor={mapeo.codigo} columnas={vista.columnas} alCambiar={(codigo) => setMapeo({ ...mapeo, codigo })} />
                    <CampoMapeo titulo="Código del proveedor" valor={mapeo.codigoProveedor} columnas={vista.columnas} alCambiar={(codigoProveedor) => setMapeo({ ...mapeo, codigoProveedor })} />
                    <CampoMapeo titulo="Descripción" valor={mapeo.descripcion} columnas={vista.columnas} alCambiar={(descripcion) => setMapeo({ ...mapeo, descripcion })} />
                    <CampoMapeo titulo="Unidad" valor={mapeo.unidad} columnas={vista.columnas} alCambiar={(unidad) => setMapeo({ ...mapeo, unidad })} />
                    <CampoMapeo titulo="Precio" valor={mapeo.precio} columnas={vista.columnas} alCambiar={(precio) => setMapeo({ ...mapeo, precio })} />
                  </div>
                  {(vista.avisos ?? []).length > 0 && (
                    <ul className="mt-3 mb-0">
                      {(vista.avisos ?? []).map((aviso) => <li key={aviso}>{aviso}</li>)}
                    </ul>
                  )}
                  <p className="mt-3 mb-2">{textoTotalResultante(vista.totalResultante)}</p>
                  {comparacion.length > 0 && (
                    <div className="table-responsive">
                      <Table size="sm" className="mb-0">
                        <thead>
                          <tr>
                            <th>Código</th>
                            <th>Descripción</th>
                            <th>Precio</th>
                            <th>Precio anterior</th>
                            <th>Clasificación</th>
                          </tr>
                        </thead>
                        <tbody>
                          {comparacion.map((fila, indice) => (
                            <tr key={`${fila.codigo}-${fila.descripcion}-${indice}`}>
                              <td>{fila.codigo}</td>
                              <td>{fila.descripcion}</td>
                              <td>{fila.precio == null ? '' : dinero(fila.precio, 2)}</td>
                              <td>{fila.precioAnterior == null ? '' : dinero(fila.precioAnterior, 2)}</td>
                              <td>{textoAccionCargue(fila.accion)}</td>
                            </tr>
                          ))}
                        </tbody>
                      </Table>
                    </div>
                  )}
                  <Button type="button" className="mt-3" disabled={cargandoArchivo} onClick={() => void cargarArchivo()}>
                    {cargandoArchivo ? 'Cargando…' : 'Cargar y guardar mapeo'}
                  </Button>
                </div>
              )}
            </section>
          )}
          {pestana === 'historial' && (
            <section className="catalogo-panel mt-3">
              {listas.isPending && <p>Cargando…</p>}
              {listas.isError && <p>No se pudo cargar el historial de cargues.</p>}
              {listas.isSuccess && listas.data.length === 0 && <p>Este proveedor no tiene cargues.</p>}
              {listas.isSuccess && listas.data.length > 0 && (
                <Table size="sm" className="mb-0">
                  <thead>
                    <tr>
                      <th>Vigente desde</th>
                      <th>Archivo</th>
                      <th>Nuevos</th>
                      <th>Precios cambiados</th>
                      <th>Unificados</th>
                    </tr>
                  </thead>
                  <tbody>
                    {listas.data.map((lista) => (
                      <tr key={lista.id}>
                        <td>{fecha(lista.vigenteDesde)}</td>
                        <td>{lista.archivo}</td>
                        <td>{lista.productosNuevos}</td>
                        <td>{lista.preciosCambiados}</td>
                        <td>{lista.unificados}</td>
                      </tr>
                    ))}
                  </tbody>
                </Table>
              )}
            </section>
          )}
        </>
      )}
      <Modal show={altaAbierta} onHide={() => setAltaAbierta(false)} centered>
        <Modal.Header closeButton>
          <Modal.Title>Agregar producto</Modal.Title>
        </Modal.Header>
        <Modal.Body>
          <Form.Group className="mb-3" controlId="alta-insumo">
            <Form.Label>Insumo</Form.Label>
            <Form.Select value={insumoId || ''} onChange={(evento) => setInsumoId(Number(evento.target.value))}>
              <option value="">Seleccione</option>
              {(disponibles.data ?? []).map((material) => (
                <option key={material.id} value={material.id}>{material.codigo} {material.descripcion}</option>
              ))}
            </Form.Select>
          </Form.Group>
          <Form.Group className="mb-3" controlId="alta-codigo">
            <Form.Label>Código del proveedor</Form.Label>
            <Form.Control value={codigoAlta} onChange={(evento) => setCodigoAlta(evento.target.value)} />
          </Form.Group>
          <Form.Group controlId="alta-precio">
            <Form.Label>Precio</Form.Label>
            <Form.Control inputMode="decimal" value={precioAlta} onChange={(evento) => setPrecioAlta(evento.target.value)} />
          </Form.Group>
        </Modal.Body>
        <Modal.Footer>
          <Button type="button" variant="outline-dark" onClick={() => setAltaAbierta(false)}>Cancelar</Button>
          <Button type="button" disabled={agregar.isPending} onClick={pedirAgregar}>Agregar</Button>
        </Modal.Footer>
      </Modal>
      <Modal show={editando != null} onHide={() => setEditando(null)} centered>
        <Modal.Header closeButton>
          <Modal.Title>Editar precio</Modal.Title>
        </Modal.Header>
        <Modal.Body>
          <p>{editando?.descripcion}</p>
          <Form.Group controlId="editar-precio">
            <Form.Label>Precio</Form.Label>
            <Form.Control inputMode="decimal" value={precioEdicion} onChange={(evento) => setPrecioEdicion(evento.target.value)} />
          </Form.Group>
        </Modal.Body>
        <Modal.Footer>
          <Button type="button" variant="outline-dark" onClick={() => setEditando(null)}>Cancelar</Button>
          <Button type="button" disabled={guardandoPrecio} onClick={() => void guardarPrecio()}>Guardar</Button>
        </Modal.Footer>
      </Modal>
      <Modal show={historialId != null} onHide={() => setHistorialId(null)} centered>
        <Modal.Header closeButton>
          <Modal.Title>Historial de precio</Modal.Title>
        </Modal.Header>
        <Modal.Body>
          {historial.isPending && <p>Cargando…</p>}
          {historial.isError && <p>No se pudo cargar el historial.</p>}
          {historial.isSuccess && historial.data.length === 0 && <p>Este producto no tiene cambios de precio.</p>}
          {historial.isSuccess && historial.data.length > 0 && (
            <Table size="sm" className="mb-0">
              <thead>
                <tr>
                  <th>Fecha</th>
                  <th>Anterior</th>
                  <th>Nuevo</th>
                  <th>Archivo</th>
                </tr>
              </thead>
              <tbody>
                {historial.data.map((fila) => (
                  <tr key={`${fila.fecha}-${fila.precioNuevo}`}>
                    <td>{fila.fecha}</td>
                    <td>{fila.precioAnterior == null ? '' : dinero(fila.precioAnterior, 2)}</td>
                    <td>{dinero(fila.precioNuevo, 2)}</td>
                    <td>{fila.archivo}</td>
                  </tr>
                ))}
              </tbody>
            </Table>
          )}
        </Modal.Body>
      </Modal>
    </section>
  )
}

function CampoMapeo({
  titulo,
  valor,
  columnas,
  alCambiar,
}: {
  titulo: string
  valor: string
  columnas: string[]
  alCambiar: (valor: string) => void
}) {
  return (
    <div className="col-md-4">
      <Form.Label>{titulo}</Form.Label>
      <Form.Select value={valor} onChange={(evento) => alCambiar(evento.target.value)}>
        <option value="">No usar</option>
        {columnas.map((columna) => (
          <option key={columna} value={columna}>{columna}</option>
        ))}
      </Form.Select>
    </div>
  )
}

function avisarExito() {
  return Swal.fire({ icon: 'success', title: '¡Finalizado!', confirmButtonColor: '#1abb9c' })
}

function avisarTexto(texto: string) {
  return Swal.fire({ icon: 'error', title: '¡Error!', text: texto, confirmButtonColor: '#1abb9c' })
}

function avisarFallo(error: unknown) {
  const repetido = axios.isAxiosError(error) ? mensajeAltaProducto(error.response?.status) : null
  return avisarTexto(repetido ?? mensajeError(error))
}
