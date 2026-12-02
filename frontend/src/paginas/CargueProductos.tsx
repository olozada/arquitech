import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Button, Form, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { dinero } from '../actas/formato'
import { cliente, mensajeError } from '../api/cliente'
import type { RegistroCatalogo } from '../catalogos/definiciones'

type ProductoProveedor = { id: number; codigo: string; descripcion: string; precio: number }

type MapeoProductos = { hoja: string; codigo: string; descripcion: string; unidad: string; precio: string }
type VistaCargue = { hojas: string[]; hoja: string; columnas: string[]; muestra: string[][]; sugerido: MapeoProductos }
type ResultadoCargue = {
  productosNuevos: number
  preciosNuevos: number
  preciosActualizados: number
  omitidos: number
  avisos: string[]
}

const mapeoVacio: MapeoProductos = { hoja: '', codigo: '', descripcion: '', unidad: '', precio: '' }

export function CargueProductos() {
  const consultas = useQueryClient()
  const [proveedorId, setProveedorId] = useState(0)
  const [archivo, setArchivo] = useState<File | null>(null)
  const [vista, setVista] = useState<VistaCargue | null>(null)
  const [mapeo, setMapeo] = useState<MapeoProductos>(mapeoVacio)
  const [leyendo, setLeyendo] = useState(false)
  const [cargandoArchivo, setCargandoArchivo] = useState(false)
  const [busqueda, setBusqueda] = useState('')

  const proveedores = useQuery({
    queryKey: ['catalogo', 'proveedores'],
    queryFn: async () => (await cliente.get<RegistroCatalogo[]>('/api/proveedores')).data,
  })
  const productos = useQuery({
    queryKey: ['proveedor-materiales', proveedorId, 'agregados'],
    enabled: proveedorId > 0,
    queryFn: async () =>
      (await cliente.get<ProductoProveedor[]>(`/api/proveedores/${proveedorId}/materiales`)).data,
  })

  function cambiarProveedor(valor: string) {
    setProveedorId(Number(valor))
    setArchivo(null)
    setVista(null)
    setMapeo(mapeoVacio)
    setBusqueda('')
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
      setMapeo({ ...respuesta.data.sugerido, hoja: respuesta.data.hoja })
    } catch (error) {
      await avisarError(error)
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
    setCargandoArchivo(true)
    try {
      const respuesta = await cliente.post<ResultadoCargue>(`/api/proveedores/${proveedorId}/materiales/cargar`, datos, { timeout: 300_000 })
      const resultado = respuesta.data
      await consultas.invalidateQueries({ queryKey: ['proveedor-materiales', proveedorId, 'agregados'] })
      const avisos = resultado.avisos.length > 0 ? ` ${resultado.avisos.join(' ')}` : ''
      await Swal.fire({
        icon: 'success',
        title: 'Cargue listo',
        text: `Productos nuevos: ${resultado.productosNuevos}. Precios nuevos: ${resultado.preciosNuevos}. Precios actualizados: ${resultado.preciosActualizados}. Omitidos: ${resultado.omitidos}.${avisos}`,
        confirmButtonColor: '#1abb9c',
      })
    } catch (error) {
      await avisarError(error)
    } finally {
      setCargandoArchivo(false)
    }
  }

  return (
    <section>
      <h1>Cargue de productos</h1>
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
                  <Form.Select
                    value={vista.hoja}
                    disabled={leyendo}
                    onChange={(evento) => void leerArchivo(evento.target.value)}
                  >
                    {vista.hojas.map((nombre, indice) => (
                      <option key={`${indice}-${nombre}`} value={nombre}>{indice + 1}. {nombre}</option>
                    ))}
                  </Form.Select>
                </Form.Group>
              )}
              <div className="row g-2">
                <CampoMapeo titulo="Código" valor={mapeo.codigo} columnas={vista.columnas} alCambiar={(codigo) => setMapeo({ ...mapeo, codigo })} />
                <CampoMapeo titulo="Descripción" valor={mapeo.descripcion} columnas={vista.columnas} alCambiar={(descripcion) => setMapeo({ ...mapeo, descripcion })} />
                <CampoMapeo titulo="Unidad" valor={mapeo.unidad} columnas={vista.columnas} alCambiar={(unidad) => setMapeo({ ...mapeo, unidad })} />
                <CampoMapeo titulo="Precio" valor={mapeo.precio} columnas={vista.columnas} alCambiar={(precio) => setMapeo({ ...mapeo, precio })} />
              </div>
              {vista.muestra.length > 0 && (
                <div className="table-responsive mt-3">
                  <Table size="sm" className="mb-0">
                    <thead>
                      <tr>{vista.columnas.map((columna) => <th key={columna}>{columna}</th>)}</tr>
                    </thead>
                    <tbody>
                      {vista.muestra.map((fila, indice) => (
                        <tr key={indice}>
                          {vista.columnas.map((columna, posicion) => <td key={columna}>{fila[posicion] ?? ''}</td>)}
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
      {proveedorId > 0 && (
        <section className="catalogo-panel mt-3">
          <h2>Productos del proveedor</h2>
          <ListaProductos
            cargando={productos.isPending}
            error={productos.isError}
            productos={productos.data ?? []}
            busqueda={busqueda}
            alBuscar={setBusqueda}
          />
        </section>
      )}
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
    <div className="col-md-3">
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

function ListaProductos({
  productos,
  cargando,
  error,
  busqueda,
  alBuscar,
}: {
  productos: ProductoProveedor[]
  cargando: boolean
  error: boolean
  busqueda: string
  alBuscar: (valor: string) => void
}) {
  if (cargando) {
    return <p>Cargando…</p>
  }

  if (error) {
    return <p>No se pudieron cargar los productos.</p>
  }

  if (productos.length === 0) {
    return <p>Este proveedor todavía no tiene productos.</p>
  }

  const texto = busqueda.trim().toLowerCase()
  const visibles = texto.length === 0
    ? productos
    : productos.filter((producto) =>
        producto.codigo.toLowerCase().includes(texto) || producto.descripcion.toLowerCase().includes(texto))

  return (
    <>
      <Form.Group className="mb-3" controlId="buscar-productos">
        <Form.Label>Buscar</Form.Label>
        <Form.Control
          value={busqueda}
          placeholder="Código o descripción"
          onChange={(evento) => alBuscar(evento.target.value)}
        />
      </Form.Group>
      <p>{visibles.length} de {productos.length} productos.</p>
      {visibles.length === 0 ? (
        <p>Ningún producto coincide con la búsqueda.</p>
      ) : (
        <div className="table-responsive">
          <Table hover className="catalogo-tabla tabla-productos mb-0">
            <thead>
              <tr>
                <th className="col-codigo">Código</th>
                <th>Descripción</th>
                <th className="col-precio">Precio</th>
              </tr>
            </thead>
            <tbody>
              {visibles.map((producto) => (
                <tr key={producto.id}>
                  <td className="col-codigo">{producto.codigo}</td>
                  <td>{producto.descripcion}</td>
                  <td className="col-precio">{dinero(producto.precio, 2)}</td>
                </tr>
              ))}
            </tbody>
          </Table>
        </div>
      )}
    </>
  )
}

function avisarTexto(texto: string) {
  return Swal.fire({ icon: 'error', title: '¡Error!', text: texto, confirmButtonColor: '#1abb9c' })
}

function avisarError(error: unknown) {
  return avisarTexto(mensajeError(error))
}
