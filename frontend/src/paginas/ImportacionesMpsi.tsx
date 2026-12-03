import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Alert, Button, Form, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { cliente, mensajeError } from '../api/cliente'
import type { Pagina } from '../api/pagina'

type Proveedor = { id: number; codigo: string; nombre: string }
type HojaVista = {
  nombre: string
  encabezadoSugerido: number
  encabezados: string[]
  mapeoSugerido: Record<string, number | null>
  muestra: (string | null)[][]
}
type Vista = { hojas: HojaVista[] }
type Lote = {
  id: number
  proveedorId: number
  archivo: string
  estado: string
  total: number
  validas: number
  invalidas: number
  duplicadas: number
  omitidas: number
  aviso: string | null
}
type Fila = {
  id: number
  numero: number
  codigo: string | null
  descripcion: string | null
  estado: string
  mensaje: string | null
  precioVigente: number | null
  confirmacion: string
}

const campos = [
  ['codigo', 'Código'],
  ['descripcion', 'Descripción'],
  ['unidad', 'Unidad'],
  ['precio', 'Precio'],
] as const

export function ImportacionesMpsi() {
  const [proveedorId, setProveedorId] = useState(0)
  const [archivo, setArchivo] = useState<File | null>(null)
  const [vista, setVista] = useState<Vista | null>(null)
  const [hoja, setHoja] = useState('')
  const [mapeo, setMapeo] = useState<Record<string, number>>({})
  const [lote, setLote] = useState<Lote | null>(null)
  const [filas, setFilas] = useState<Fila[]>([])
  const [ocupado, setOcupado] = useState(false)

  const proveedores = useQuery({
    queryKey: ['mpsi', 'suppliers'],
    queryFn: async () => (await cliente.get<Proveedor[]>('/api/mpsi/suppliers')).data,
  })

  const lotes = useQuery({
    queryKey: ['mpsi', 'imports'],
    queryFn: async () => (await cliente.get<Pagina<Lote>>('/api/mpsi/imports', { params: { pagina: 1, tamano: 20 } })).data,
  })

  function elegirHoja(nombre: string, origen: Vista | null = vista) {
    const elegida = origen?.hojas.find((item) => item.nombre === nombre)
    setHoja(nombre)
    const siguiente: Record<string, number> = {}
    for (const [campo] of campos) {
      const columna = elegida?.mapeoSugerido[campo]
      if (columna) {
        siguiente[campo] = columna
      }
    }
    setMapeo(siguiente)
  }

  async function previsualizar() {
    if (!archivo || proveedorId <= 0) {
      await Swal.fire({ icon: 'warning', title: 'Falta el proveedor o el archivo', confirmButtonColor: '#1abb9c' })
      return
    }

    const datos = new FormData()
    datos.append('archivo', archivo)
    setOcupado(true)
    try {
      const respuesta = await cliente.post<Vista>('/api/mpsi/imports/preview', datos, { timeout: 70_000 })
      setVista(respuesta.data)
      setLote(null)
      setFilas([])
      const primera = respuesta.data.hojas[0]?.nombre ?? ''
      elegirHoja(primera, respuesta.data)
    } catch (error) {
      await Swal.fire({ icon: 'error', title: mensajeError(error), confirmButtonColor: '#1abb9c' })
    } finally {
      setOcupado(false)
    }
  }

  async function importar() {
    if (!archivo || !hoja || !mapeo.codigo || !mapeo.descripcion || !mapeo.unidad || !mapeo.precio) {
      await Swal.fire({ icon: 'warning', title: 'Complete el mapeo de columnas', confirmButtonColor: '#1abb9c' })
      return
    }

    const datos = new FormData()
    datos.append('archivo', archivo)
    datos.append('proveedorId', String(proveedorId))
    datos.append('hoja', hoja)
    datos.append('filaEncabezado', String(vista?.hojas.find((item) => item.nombre === hoja)?.encabezadoSugerido ?? 1))
    datos.append('columnaCodigo', String(mapeo.codigo))
    datos.append('columnaDescripcion', String(mapeo.descripcion))
    datos.append('columnaUnidad', String(mapeo.unidad))
    datos.append('columnaPrecio', String(mapeo.precio))
    datos.append('forzar', 'false')
    setOcupado(true)
    try {
      const respuesta = await cliente.post<Lote>('/api/mpsi/imports', datos, { timeout: 70_000 })
      setLote(respuesta.data)
      if (respuesta.data.aviso) {
        await Swal.fire({ icon: 'warning', title: respuesta.data.aviso, confirmButtonColor: '#1abb9c' })
      }
      await lotes.refetch()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: mensajeError(error), confirmButtonColor: '#1abb9c' })
    } finally {
      setOcupado(false)
    }
  }

  async function procesar() {
    if (!lote) {
      return
    }

    setOcupado(true)
    try {
      await cliente.post(`/api/mpsi/imports/${lote.id}/process`, null, { timeout: 30_000 })
      const final = await esperar(lote.id)
      setLote(final)
      const pagina = await cliente.get<Pagina<Fila>>(`/api/mpsi/imports/${lote.id}/rows`, { params: { pagina: 1, tamano: 50 } })
      setFilas(pagina.data.items)
      await lotes.refetch()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: mensajeError(error), confirmButtonColor: '#1abb9c' })
    } finally {
      setOcupado(false)
    }
  }

  async function confirmar(fila: Fila) {
    const precio = window.prompt('Precio corregido', fila.precioVigente?.toString() ?? '')
    if (!precio) {
      return
    }

    try {
      await cliente.post(`/api/mpsi/imports/${lote!.id}/rows/${fila.id}/confirm-price`, {
        accion: 'Correct',
        precio: Number(precio),
        razon: 'Corrección en pantalla',
      })
      await procesar()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: mensajeError(error), confirmButtonColor: '#1abb9c' })
    }
  }

  const hojaVista = vista?.hojas.find((item) => item.nombre === hoja)

  return (
    <section>
      <h1>Importaciones MPSI</h1>
      <div className="catalogo-panel">
        <Form.Group className="mb-3" controlId="mpsi-proveedor">
          <Form.Label>Proveedor</Form.Label>
          <Form.Select value={proveedorId || ''} onChange={(evento) => setProveedorId(Number(evento.target.value))}>
            <option value="">Seleccione</option>
            {(proveedores.data ?? []).map((proveedor) => (
              <option key={proveedor.id} value={proveedor.id}>
                {proveedor.codigo} — {proveedor.nombre}
              </option>
            ))}
          </Form.Select>
        </Form.Group>
        <Form.Group className="mb-3" controlId="mpsi-archivo">
          <Form.Label>Archivo .xlsx</Form.Label>
          <Form.Control
            type="file"
            accept=".xlsx"
            onChange={(evento) => setArchivo((evento.target as HTMLInputElement).files?.[0] ?? null)}
          />
        </Form.Group>
        <Button onClick={() => void previsualizar()} disabled={ocupado}>
          Previsualizar
        </Button>
      </div>

      {vista && (
        <div className="catalogo-panel">
          <Form.Group className="mb-3" controlId="mpsi-hoja">
            <Form.Label>Hoja</Form.Label>
            <Form.Select value={hoja} onChange={(evento) => elegirHoja(evento.target.value)}>
              {vista.hojas.map((item) => (
                <option key={item.nombre} value={item.nombre}>
                  {item.nombre}
                </option>
              ))}
            </Form.Select>
          </Form.Group>
          {campos.map(([campo, etiqueta]) => (
            <Form.Group className="mb-3" key={campo} controlId={`mpsi-${campo}`}>
              <Form.Label>{etiqueta}</Form.Label>
              <Form.Select
                value={mapeo[campo] ?? ''}
                onChange={(evento) => setMapeo({ ...mapeo, [campo]: Number(evento.target.value) })}
              >
                <option value="">Seleccione</option>
                {(hojaVista?.encabezados ?? []).map((titulo, indice) => (
                  <option key={`${titulo}-${indice}`} value={indice + 1}>
                    {indice + 1}. {titulo}
                  </option>
                ))}
              </Form.Select>
            </Form.Group>
          ))}
          <Button onClick={() => void importar()} disabled={ocupado}>
            Importar
          </Button>
          {hojaVista && hojaVista.muestra.length > 0 && (
            <Table size="sm" className="mt-3">
              <thead>
                <tr>
                  {hojaVista.encabezados.map((titulo) => (
                    <th key={titulo}>{titulo}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {hojaVista.muestra.map((fila, indice) => (
                  <tr key={indice}>
                    {fila.map((celda, columna) => (
                      <td key={columna}>{celda}</td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </Table>
          )}
        </div>
      )}

      {lote && (
        <div className="catalogo-panel">
          {lote.aviso && <Alert variant="warning">{lote.aviso}</Alert>}
          <p>
            Lote {lote.id}: {lote.estado}. Válidas {lote.validas}, inválidas {lote.invalidas}, duplicadas {lote.duplicadas}, omitidas {lote.omitidas}.
          </p>
          <Button onClick={() => void procesar()} disabled={ocupado}>
            Procesar
          </Button>{' '}
          <a href={`/api/mpsi/imports/${lote.id}/report`}>Descargar CSV</a>
          {filas.length > 0 && (
            <Table size="sm" className="mt-3">
              <thead>
                <tr>
                  <th>Fila</th>
                  <th>Código</th>
                  <th>Estado</th>
                  <th>Mensaje</th>
                  <th>Precio</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {filas.map((fila) => (
                  <tr key={fila.id}>
                    <td>{fila.numero}</td>
                    <td>{fila.codigo}</td>
                    <td>{fila.estado}</td>
                    <td>{fila.mensaje}</td>
                    <td>{fila.precioVigente}</td>
                    <td>
                      {fila.confirmacion === 'Pending' && (
                        <Button size="sm" onClick={() => void confirmar(fila)}>
                          Corregir
                        </Button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </Table>
          )}
        </div>
      )}

      <Table size="sm">
        <thead>
          <tr>
            <th>Lote</th>
            <th>Archivo</th>
            <th>Estado</th>
            <th>Válidas</th>
            <th>Inválidas</th>
          </tr>
        </thead>
        <tbody>
          {(lotes.data?.items ?? []).map((item) => (
            <tr key={item.id}>
              <td>{item.id}</td>
              <td>{item.archivo}</td>
              <td>{item.estado}</td>
              <td>{item.validas}</td>
              <td>{item.invalidas}</td>
            </tr>
          ))}
        </tbody>
      </Table>
    </section>
  )
}

async function esperar(id: number) {
  for (let intento = 0; intento < 30; intento += 1) {
    const { data } = await cliente.get<Lote>(`/api/mpsi/imports/${id}`)
    if (data.estado === 'Completed' || data.estado === 'Failed' || data.estado === 'Duplicate') {
      return data
    }

    await new Promise((resolver) => setTimeout(resolver, 1000))
  }

  return (await cliente.get<Lote>(`/api/mpsi/imports/${id}`)).data
}
