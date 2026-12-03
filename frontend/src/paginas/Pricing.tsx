import { useEffect, useMemo, useState } from 'react'
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Button, Col, Form, Modal, Row, Table } from 'react-bootstrap'
import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import Swal from 'sweetalert2'
import { colorLinea, colorRejilla } from '../dashboard/colores'
import { dinero, fecha } from '../actas/formato'
import { cliente, mensajeDeError, mensajeError } from '../api/cliente'
import { useSesion } from '../auth/contextoSesion'
import { esAdministrador } from '../auth/perfiles'
import { Paginador } from '../componentes/Paginador'

type Oferta = {
  city: string
  scrapeDay: string | null
  priceNormal: number | null
  priceDiscount: number | null
  effectivePrice: number | null
  stock: number | null
  productLink: string | null
}

type Producto = {
  ean: string
  name: string
  brand: string | null
  imageLink: string | null
  offers: Oferta[]
}

type ConsultaProductos = {
  page: number
  pageSize: number
  totalProducts: number
  totalPages: number
  products: Producto[]
}

type Punto = {
  scrapeDay: string | null
  priceNormal: number | null
  priceDiscount: number | null
  effectivePrice: number | null
}

type Historico = {
  ean: string
  name: string
  from: string | null
  to: string | null
  series: { city: string; points: Punto[] }[]
}

type LineaCarrito = {
  clave: string
  ean: string
  nombre: string
  marca: string | null
  ciudad: string
  precio: number
  fechaDato: string | null
  enlace: string | null
  cantidad: number
}

type Consulta = {
  nombre?: string
  sku?: string
  ciudad?: string
  pagina: number
  tamano: number
}

const ciudades = [
  { valor: '', etiqueta: 'Todas las ciudades' },
  { valor: 'armenia', etiqueta: 'Armenia' },
  { valor: 'barranquilla', etiqueta: 'Barranquilla' },
  { valor: 'bogota', etiqueta: 'Bogotá' },
  { valor: 'cali', etiqueta: 'Cali' },
  { valor: 'cartagena', etiqueta: 'Cartagena' },
  { valor: 'manizales', etiqueta: 'Manizales' },
  { valor: 'medellin', etiqueta: 'Medellín' },
  { valor: 'pereira', etiqueta: 'Pereira' },
  { valor: 'santa marta', etiqueta: 'Santa Marta' },
]

const claveCarrito = 'arquitectos.pricing.carrito'

function sinTilde(valor: string) {
  return valor.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase()
}

function ofertaDe(producto: Producto, ciudad: string) {
  if (ciudad) {
    const buscada = ciudades.find((item) => item.valor === ciudad)?.etiqueta ?? ciudad
    return producto.offers.find((oferta) => sinTilde(oferta.city) === sinTilde(buscada))
      ?? producto.offers[0]
  }

  return producto.offers.find((oferta) => sinTilde(oferta.city) === 'bogota') ?? producto.offers[0]
}

function serieDelMes(puntos: Punto[]) {
  const porDia = new Map<string, number>()
  for (const punto of puntos) {
    if (punto.scrapeDay && punto.effectivePrice != null) {
      porDia.set(punto.scrapeDay.slice(0, 10), punto.effectivePrice)
    }
  }

  const fin = new Date()
  fin.setHours(0, 0, 0, 0)
  return Array.from({ length: 30 }, (_, indice) => {
    const dia = new Date(fin)
    dia.setDate(fin.getDate() - (29 - indice))
    const clave = `${dia.getFullYear()}-${String(dia.getMonth() + 1).padStart(2, '0')}-${String(dia.getDate()).padStart(2, '0')}`
    return {
      etiqueta: `${String(dia.getDate()).padStart(2, '0')}/${String(dia.getMonth() + 1).padStart(2, '0')}`,
      precio: porDia.get(clave) ?? null,
    }
  })
}

function nombrePorDefecto() {
  const hoy = new Date()
  const dia = String(hoy.getDate()).padStart(2, '0')
  const mes = String(hoy.getMonth() + 1).padStart(2, '0')
  return `Cotización ${dia}/${mes}/${hoy.getFullYear()}`
}

function compararLinea(a: LineaCotizacion, b: LineaCotizacion, columna: ColumnaDetalle) {
  if (columna === 'precio' || columna === 'cantidad' || columna === 'subtotal') {
    const valor = { precio: a.precio - b.precio, cantidad: a.cantidad - b.cantidad, subtotal: a.subtotal - b.subtotal }
    return valor[columna]
  }

  const texto = columna === 'codigo'
    ? [codigoVisible(a.ean), codigoVisible(b.ean)]
    : [a.nombre, b.nombre]
  return texto[0].localeCompare(texto[1], 'es', { numeric: true, sensitivity: 'base' })
}

function EncabezadoOrden({
  columna,
  activa,
  alOrdenar,
  derecha,
  children,
}: {
  columna: ColumnaDetalle
  activa: { columna: ColumnaDetalle; ascendente: boolean }
  alOrdenar: (columna: ColumnaDetalle) => void
  derecha?: boolean
  children: string
}) {
  const marca = activa.columna === columna ? (activa.ascendente ? ' ▲' : ' ▼') : ''
  return (
    <th className={derecha ? 'text-end' : undefined}>
      <button type="button" className="btn btn-link p-0 text-decoration-none text-reset fw-semibold" onClick={() => alOrdenar(columna)}>
        {children}{marca}
      </button>
    </th>
  )
}

function codigoVisible(ean: string) {
  const partes = ean.split('-').map((parte) => parte.trim()).filter(Boolean)
  if (partes.length >= 3 && partes[0].toUpperCase() === 'SIN') {
    return partes.slice(2).join('-')
  }

  return ean
}

function ciudadesDe(lineas: { ciudad: string }[]) {
  return [...new Set(lineas.map((linea) => linea.ciudad.trim()).filter(Boolean))]
}

function fechaHora(valor: string) {
  const fechaValor = new Date(valor)
  if (Number.isNaN(fechaValor.getTime())) {
    return valor
  }

  return fechaValor.toLocaleString('es-CO', { dateStyle: 'short', timeStyle: 'short' })
}

type LineaCotizacion = {
  ean: string
  nombre: string
  marca: string | null
  ciudad: string
  precio: number
  cantidad: number
  subtotal: number
  fechaDato: string | null
  enlace: string | null
}

type CotizacionResumen = {
  id: number
  numeroTexto: string
  nombre: string
  creadaEn: string
  creadaPor: string
  total: number
}

type Cotizacion = CotizacionResumen & {
  lineas: LineaCotizacion[]
}

function leerCarrito(): LineaCarrito[] {
  try {
    const guardado = JSON.parse(localStorage.getItem(claveCarrito) ?? '[]') as LineaCarrito[]
    return Array.isArray(guardado)
      ? guardado.filter((linea) => linea?.ean && linea.cantidad > 0 && Number.isFinite(linea.precio))
      : []
  } catch {
    return []
  }
}

async function imprimirCotizacion(nombre: string, lineas: LineaCotizacion[], sinPrecios = false) {
  const { data } = await cliente.post<Blob>('/api/pricing/pdf', {
    nombre,
    lineas: lineas.map((linea) => ({
      ean: linea.ean,
      nombre: linea.nombre,
      marca: linea.marca,
      ciudad: linea.ciudad,
      precio: linea.precio,
      cantidad: linea.cantidad,
      fechaDato: linea.fechaDato,
      enlace: linea.enlace,
    })),
  }, { params: { sinPrecios: sinPrecios || undefined }, responseType: 'blob', timeout: 60_000 })
  const url = URL.createObjectURL(new Blob([data], { type: 'application/pdf' }))
  window.open(url, '_blank', 'noopener')
  window.setTimeout(() => URL.revokeObjectURL(url), 60_000)
}

export function Pricing() {
  const { sesion } = useSesion()
  const navegar = useNavigate()
  const cotizaciones = useQuery({
    queryKey: ['pricing-cotizaciones'],
    queryFn: async () => (await cliente.get<CotizacionResumen[]>('/api/pricing/cotizaciones')).data,
  })

  async function eliminarCotizacion(item: CotizacionResumen) {
    const confirmacion = await Swal.fire({
      icon: 'question',
      title: `¿Eliminar ${item.numeroTexto}?`,
      text: item.nombre,
      showCancelButton: true,
      confirmButtonText: 'Eliminar',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#d9534f',
    })
    if (!confirmacion.isConfirmed) {
      return
    }

    try {
      await cliente.delete(`/api/pricing/cotizaciones/${item.id}`)
      await cotizaciones.refetch()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo eliminar', text: mensajeError(error) })
    }
  }

  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/" replace />
  }

  return (
    <section>
      <div className="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
        <h1 className="mb-0">Cotizaciones pricing</h1>
        <Button type="button" onClick={() => navegar('/compras/pricing/nueva')}>Nueva cotización</Button>
      </div>
      {cotizaciones.isPending && <p>Cargando cotizaciones…</p>}
      {cotizaciones.isError && <p className="text-danger">{mensajeError(cotizaciones.error)}</p>}
      {cotizaciones.data && cotizaciones.data.length === 0 && <p>No hay cotizaciones.</p>}
      {(cotizaciones.data?.length ?? 0) > 0 && (
        <Table hover size="sm" className="catalogo-tabla">
          <thead>
            <tr>
              <th>Número</th>
              <th>Nombre</th>
              <th>Fecha</th>
              <th>Creada por</th>
              <th className="text-end">Total</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {cotizaciones.data!.map((item) => (
              <tr key={item.id}>
                <td><Link to={`/compras/pricing/${item.id}`}>{item.numeroTexto}</Link></td>
                <td>{item.nombre}</td>
                <td>{fechaHora(item.creadaEn)}</td>
                <td>{item.creadaPor}</td>
                <td className="text-end">{dinero(item.total)}</td>
                <td className="text-nowrap">
                  <Link to={`/compras/pricing/${item.id}`} className="btn btn-sm btn-primary me-1">Detalle</Link>
                  <Button size="sm" variant="outline-danger" onClick={() => void eliminarCotizacion(item)}>Eliminar</Button>
                </td>
              </tr>
            ))}
          </tbody>
        </Table>
      )}
    </section>
  )
}

type ColumnaDetalle = 'codigo' | 'producto' | 'precio' | 'cantidad' | 'subtotal'

export function DetalleCotizacionPricing() {
  const { sesion } = useSesion()
  const { id } = useParams()
  const cotizacionId = Number(id)
  const [imprimiendo, setImprimiendo] = useState<'informe' | 'solicitud' | null>(null)
  const [orden, setOrden] = useState<{ columna: ColumnaDetalle; ascendente: boolean }>({ columna: 'codigo', ascendente: true })
  const cotizacion = useQuery({
    queryKey: ['pricing-cotizacion', cotizacionId],
    enabled: Number.isInteger(cotizacionId) && cotizacionId > 0,
    queryFn: async () => (await cliente.get<Cotizacion>(`/api/pricing/cotizaciones/${cotizacionId}`)).data,
  })

  const lineas = useMemo(() => {
    const origen = cotizacion.data?.lineas ?? []
    const factor = orden.ascendente ? 1 : -1
    return [...origen].sort((a, b) => compararLinea(a, b, orden.columna) * factor)
  }, [cotizacion.data, orden])

  function alternarOrden(columna: ColumnaDetalle) {
    setOrden((actual) => actual.columna === columna
      ? { columna, ascendente: !actual.ascendente }
      : { columna, ascendente: true })
  }

  async function renombrar(valor: string) {
    const actual = cotizacion.data
    const limpio = valor.trim()
    if (!actual || !limpio || limpio === actual.nombre) {
      return
    }

    try {
      await cliente.put(`/api/pricing/cotizaciones/${actual.id}`, { nombre: limpio })
      await cotizacion.refetch()
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo cambiar el nombre', text: mensajeError(error) })
    }
  }

  async function imprimir(sinPrecios: boolean) {
    if (!cotizacion.data) {
      return
    }

    setImprimiendo(sinPrecios ? 'solicitud' : 'informe')
    try {
      await imprimirCotizacion(cotizacion.data.nombre, lineas, sinPrecios)
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo imprimir', text: await mensajeDeError(error) })
    } finally {
      setImprimiendo(null)
    }
  }

  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/" replace />
  }

  return (
    <section>
      <p className="mb-2"><Link to="/compras/pricing">Volver a cotizaciones</Link></p>
      {cotizacion.isPending && <p>Cargando cotización…</p>}
      {cotizacion.isError && <p className="text-danger">{mensajeError(cotizacion.error)}</p>}
      {cotizacion.data && (
        <>
          <div className="d-flex flex-wrap justify-content-between align-items-end gap-2 mb-3">
            <div>
              <h1 className="h3 mb-2">{cotizacion.data.numeroTexto}</h1>
              <Form.Control
                key={`${cotizacion.data.id}-${cotizacion.data.nombre}`}
                defaultValue={cotizacion.data.nombre}
                onBlur={(evento) => void renombrar(evento.target.value)}
              />
              <p className="text-secondary mb-0 mt-2">
                {fechaHora(cotizacion.data.creadaEn)} · {cotizacion.data.creadaPor}
                {ciudadesDe(cotizacion.data.lineas).length > 0 && ` · Ciudad: ${ciudadesDe(cotizacion.data.lineas).join(', ')}`}
              </p>
            </div>
            <div className="d-flex flex-wrap gap-2">
              <Button disabled={imprimiendo != null} onClick={() => void imprimir(false)}>
                {imprimiendo === 'informe' ? 'Preparando…' : 'Imprimir'}
              </Button>
              <Button disabled={imprimiendo != null} onClick={() => void imprimir(true)}>
                {imprimiendo === 'solicitud' ? 'Preparando…' : 'Imprimir sin precios'}
              </Button>
            </div>
          </div>
          <Table hover size="sm" className="catalogo-tabla">
            <thead>
              <tr>
                <EncabezadoOrden columna="codigo" activa={orden} alOrdenar={alternarOrden}>Código</EncabezadoOrden>
                <EncabezadoOrden columna="producto" activa={orden} alOrdenar={alternarOrden}>Producto</EncabezadoOrden>
                <EncabezadoOrden columna="precio" activa={orden} alOrdenar={alternarOrden} derecha>Precio</EncabezadoOrden>
                <EncabezadoOrden columna="cantidad" activa={orden} alOrdenar={alternarOrden} derecha>Cantidad</EncabezadoOrden>
                <EncabezadoOrden columna="subtotal" activa={orden} alOrdenar={alternarOrden} derecha>Subtotal</EncabezadoOrden>
              </tr>
            </thead>
            <tbody>
              {lineas.map((linea) => (
                <tr key={`${linea.ean}-${linea.ciudad}`}>
                  <td>{codigoVisible(linea.ean)}</td>
                  <td>
                    <div>{linea.nombre}</div>
                    {linea.enlace && (
                      <small className="text-secondary">
                        <a href={linea.enlace} target="_blank" rel="noreferrer">ver en Homecenter</a>
                      </small>
                    )}
                  </td>
                  <td className="text-end">{dinero(linea.precio)}</td>
                  <td className="text-end">{linea.cantidad}</td>
                  <td className="text-end">{dinero(linea.subtotal)}</td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <th colSpan={4} className="text-end">Total</th>
                <th className="text-end">{dinero(cotizacion.data.total)}</th>
              </tr>
            </tfoot>
          </Table>
        </>
      )}
    </section>
  )
}

export function NuevaCotizacionPricing() {
  const { sesion } = useSesion()
  const navegar = useNavigate()
  const [nombre, setNombre] = useState('')
  const [sku, setSku] = useState('')
  const [ciudad, setCiudad] = useState('bogota')
  const [consulta, setConsulta] = useState<Consulta | null>(null)
  const [cantidades, setCantidades] = useState<Record<string, string>>({})
  const [carrito, setCarrito] = useState<LineaCarrito[]>(leerCarrito)
  const [historicoProducto, setHistoricoProducto] = useState<{ ean: string; nombre: string } | null>(null)
  const [nombreCotizacion, setNombreCotizacion] = useState(nombrePorDefecto)
  const [archivo, setArchivo] = useState<File | null>(null)
  const [archivoClave, setArchivoClave] = useState(0)
  const [cargandoExcel, setCargandoExcel] = useState(false)

  useEffect(() => {
    localStorage.setItem(claveCarrito, JSON.stringify(carrito))
  }, [carrito])

  const busqueda = useQuery({
    queryKey: ['pricing-productos', consulta],
    enabled: consulta != null,
    queryFn: async () =>
      (await cliente.get<ConsultaProductos>('/api/pricing/productos', { params: consulta })).data,
  })
  const historico = useQuery({
    queryKey: ['pricing-historico', historicoProducto?.ean],
    enabled: historicoProducto != null,
    queryFn: async () =>
      (await cliente.get<Historico>(`/api/pricing/productos/${encodeURIComponent(historicoProducto!.ean)}/historico`, {
        params: { dias: 30 },
      })).data,
  })

  const total = useMemo(
    () => carrito.reduce((suma, linea) => suma + linea.precio * linea.cantidad, 0),
    [carrito],
  )
  const serie = useMemo(() => {
    const ciudadElegida = ciudades.find((item) => item.valor === (ciudad || 'bogota'))?.etiqueta ?? 'Bogotá'
    const puntos = (historico.data?.series ?? [])
      .filter((item) => sinTilde(item.city) === sinTilde(ciudadElegida))
      .flatMap((item) => item.points)
    const dias = serieDelMes(puntos)
    const valores = dias.flatMap((dia) => (dia.precio == null ? [] : [dia.precio]))
    const minimo = valores.length === 0 ? 0 : Math.min(...valores)
    const maximo = valores.length === 0 ? 0 : Math.max(...valores)
    const margen = Math.max((maximo - minimo) * 0.35, maximo * 0.01, 1)
    return { ciudadElegida, dias, dominio: [minimo - margen, maximo + margen] as [number, number], hayDatos: valores.length > 0 }
  }, [historico.data, ciudad])

  function buscar(pagina = 1) {
    const nombreLimpio = nombre.trim()
    const skuLimpio = sku.trim()
    if (!nombreLimpio && !skuLimpio) {
      void Swal.fire({ icon: 'warning', title: 'Falta el producto', text: 'Escriba el nombre o el número de Homecenter.' })
      return
    }

    setConsulta({
      nombre: skuLimpio ? undefined : nombreLimpio,
      sku: skuLimpio || undefined,
      ciudad: ciudad || undefined,
      pagina,
      tamano: 20,
    })
  }

  async function cargarExcel() {
    if (!archivo) {
      void Swal.fire({ icon: 'warning', title: 'Falta el Excel', text: 'Seleccione un archivo con el código de Homecenter y la cantidad.' })
      return
    }

    const datos = new FormData()
    datos.append('archivo', archivo)
    setCargandoExcel(true)
    try {
      const respuesta = await cliente.post<{
        lineas: Omit<LineaCarrito, 'clave'>[]
        noEncontrados: string[]
        sinPrecio: string[]
      }>('/api/pricing/excel', datos, {
        params: { ciudad: ciudad || undefined },
        timeout: 120_000,
      })
      const nuevas = respuesta.data.lineas
      setCarrito((actual) => {
        const siguiente = [...actual]
        for (const linea of nuevas) {
          const clave = `${linea.ean}|${sinTilde(linea.ciudad)}`
          const indice = siguiente.findIndex((item) => item.clave === clave)
          if (indice >= 0) {
            const previa = siguiente[indice]
            siguiente[indice] = { ...previa, cantidad: previa.cantidad + linea.cantidad, precio: linea.precio, nombre: linea.nombre, marca: linea.marca }
          } else {
            siguiente.push({ ...linea, clave })
          }
        }
        return siguiente
      })
      const avisos = [
        respuesta.data.noEncontrados.length > 0 ? `Sin resultado: ${respuesta.data.noEncontrados.join(', ')}` : '',
        respuesta.data.sinPrecio.length > 0 ? `Sin precio: ${respuesta.data.sinPrecio.join(', ')}` : '',
      ].filter(Boolean)
      await Swal.fire({
        icon: avisos.length > 0 ? 'warning' : 'success',
        title: `${nuevas.length} producto${nuevas.length === 1 ? '' : 's'} en la cotización`,
        text: avisos.join(' ') || 'Se actualizaron el nombre y el precio de hoy.',
      })
      setArchivo(null)
      setArchivoClave((valor) => valor + 1)
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo leer el Excel', text: mensajeError(error) })
    } finally {
      setCargandoExcel(false)
    }
  }

  async function guardarCotizacion() {
    if (carrito.length === 0) {
      return
    }

    try {
      const respuesta = await cliente.post<Cotizacion>('/api/pricing/cotizaciones', {
        nombre: nombreCotizacion.trim() || nombrePorDefecto(),
        lineas: carrito.map((linea) => ({
          ean: linea.ean,
          nombre: linea.nombre,
          marca: linea.marca,
          ciudad: linea.ciudad,
          precio: linea.precio,
          cantidad: linea.cantidad,
          fechaDato: linea.fechaDato,
          enlace: linea.enlace,
        })),
      })
      setCarrito([])
      setNombreCotizacion(nombrePorDefecto())
      await Swal.fire({
        icon: 'success',
        title: respuesta.data.numeroTexto,
        text: `La cotización «${respuesta.data.nombre}» quedó guardada.`,
      })
      navegar(`/compras/pricing/${respuesta.data.id}`)
    } catch (error) {
      await Swal.fire({ icon: 'error', title: 'No se pudo guardar', text: mensajeError(error) })
    }
  }

  function agregar(producto: Producto) {
    const oferta = ofertaDe(producto, ciudad)
    const cantidad = Number(cantidades[producto.ean] ?? '1')
    if (!oferta || oferta.effectivePrice == null) {
      void Swal.fire({ icon: 'warning', title: 'Sin precio', text: 'Este producto no tiene precio final para la ciudad elegida.' })
      return
    }

    if (!Number.isFinite(cantidad) || cantidad <= 0) {
      void Swal.fire({ icon: 'warning', title: 'Cantidad', text: 'Indique una cantidad mayor que cero.' })
      return
    }

    const clave = `${producto.ean}|${sinTilde(oferta.city)}`
    setCarrito((actual) => {
      const existente = actual.find((linea) => linea.clave === clave)
      if (existente) {
        return actual.map((linea) =>
          linea.clave === clave ? { ...linea, cantidad: linea.cantidad + cantidad, precio: oferta.effectivePrice! } : linea,
        )
      }

      return [...actual, {
        clave,
        ean: producto.ean,
        nombre: producto.name,
        marca: producto.brand,
        ciudad: oferta.city,
        precio: oferta.effectivePrice!,
        fechaDato: oferta.scrapeDay,
        enlace: oferta.productLink,
        cantidad,
      }]
    })
  }

  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/" replace />
  }

  return (
    <section>
      <p className="mb-2"><Link to="/compras/pricing">Volver a cotizaciones</Link></p>
      <h1>Nueva cotización</h1>
      <p className="text-secondary">
        Precios de Homecenter. La sesión del servicio se renueva sola y vence cada día a medianoche.
        El total usa el precio final de la ciudad.
      </p>
      <Form
        className="mb-3"
        onSubmit={(evento) => {
          evento.preventDefault()
          buscar(1)
        }}
      >
        <Row className="g-2 align-items-end">
          <Col md={4}>
            <Form.Label>Nombre</Form.Label>
            <Form.Control value={nombre} onChange={(evento) => setNombre(evento.target.value)} placeholder="taladro inalambrico" />
          </Col>
          <Col md={2}>
            <Form.Label>Número Homecenter</Form.Label>
            <Form.Control value={sku} onChange={(evento) => setSku(evento.target.value)} placeholder="420725" />
          </Col>
          <Col md={3}>
            <Form.Label>Ciudad</Form.Label>
            <Form.Select value={ciudad} onChange={(evento) => setCiudad(evento.target.value)}>
              {ciudades.map((item) => (
                <option key={item.valor} value={item.valor}>{item.etiqueta}</option>
              ))}
            </Form.Select>
          </Col>
          <Col md="auto">
            <Button type="submit" disabled={busqueda.isFetching}>Buscar</Button>
          </Col>
        </Row>
      </Form>

      {busqueda.isError && <p className="text-danger">{mensajeError(busqueda.error)}</p>}
      <Table hover size="sm" className="catalogo-tabla">
        <thead>
          <tr>
            <th />
            <th>Producto</th>
            <th>Ciudad</th>
            <th className="text-end">Normal</th>
            <th className="text-end">Descuento</th>
            <th className="text-end">Precio final</th>
            <th>Cantidad</th>
            <th />
          </tr>
        </thead>
        <tbody>
          {(busqueda.data?.products ?? []).map((producto) => {
            const oferta = ofertaDe(producto, ciudad)
            return (
              <tr key={producto.ean}>
                <td>
                  {producto.imageLink && (
                    <img src={producto.imageLink} alt="" width={48} height={48} style={{ objectFit: 'contain' }} />
                  )}
                </td>
                <td>
                  <div>{producto.name}</div>
                  <small className="text-secondary">{producto.brand} · {producto.ean}</small>
                </td>
                <td>{oferta?.city ?? ''}</td>
                <td className="text-end">{oferta?.priceNormal == null ? '' : dinero(oferta.priceNormal)}</td>
                <td className="text-end">{oferta?.priceDiscount == null ? '' : dinero(oferta.priceDiscount)}</td>
                <td className="text-end">{oferta?.effectivePrice == null ? '' : dinero(oferta.effectivePrice)}</td>
                <td style={{ width: 110 }}>
                  <Form.Control
                    size="sm"
                    value={cantidades[producto.ean] ?? '1'}
                    onChange={(evento) => setCantidades((actual) => ({ ...actual, [producto.ean]: evento.target.value }))}
                  />
                </td>
                <td className="text-nowrap">
                  <Button size="sm" className="me-1" onClick={() => agregar(producto)}>Agregar</Button>
                  <Button size="sm" variant="outline-secondary" onClick={() => setHistoricoProducto({ ean: producto.ean, nombre: producto.name })}>Histórico</Button>
                </td>
              </tr>
            )
          })}
        </tbody>
      </Table>
      {busqueda.data && (
        <Paginador
          pagina={busqueda.data.page}
          total={busqueda.data.totalProducts}
          tamano={busqueda.data.pageSize || 20}
          alCambiar={(pagina) => buscar(pagina)}
        />
      )}

      <Modal show={historicoProducto != null} onHide={() => setHistoricoProducto(null)} size="lg" centered>
        <Modal.Header closeButton>
          <Modal.Title>Histórico {historico.data?.name ?? historicoProducto?.nombre}</Modal.Title>
        </Modal.Header>
        <Modal.Body>
          <p className="text-secondary mb-3">
            Precio final en {serie.ciudadElegida}, día a día del último mes.
          </p>
          {historico.isPending && <p>Cargando histórico…</p>}
          {historico.isError && <p className="text-danger">{mensajeError(historico.error)}</p>}
          {historico.isSuccess && !serie.hayDatos && <p>No hay precios de ese mes para {serie.ciudadElegida}.</p>}
          {serie.hayDatos && (
            <div className="grafico-alto">
              <ResponsiveContainer width="100%" height="100%">
                <LineChart data={serie.dias} margin={{ top: 8, right: 12, left: 8, bottom: 8 }}>
                  <CartesianGrid stroke={colorRejilla} strokeDasharray="3 3" />
                  <XAxis dataKey="etiqueta" interval={2} tick={{ fontSize: 12 }} />
                  <YAxis
                    domain={serie.dominio}
                    width={88}
                    tickFormatter={(valor: number) => dinero(valor)}
                    tick={{ fontSize: 12 }}
                  />
                  <Tooltip
                    formatter={(valor) => [valor == null ? 'Sin dato' : dinero(Number(valor)), 'Precio final']}
                  />
                  <Line
                    type="monotone"
                    dataKey="precio"
                    name="Precio final"
                    stroke={colorLinea}
                    strokeWidth={2}
                    connectNulls
                    dot={{ r: 3 }}
                  />
                </LineChart>
              </ResponsiveContainer>
            </div>
          )}
        </Modal.Body>
      </Modal>

      <h2 className="h4 mt-4">Cotización</h2>
      <p className="text-secondary">
        El Excel trae Código, Descripción, Precio y Cantidad. La cantidad entra en la cotización; si una fila no la trae, entra con 1. El precio del archivo no se usa: se consultan los códigos juntos y se toma el nombre y el precio de hoy.
      </p>
      <Row className="g-2 align-items-end mb-3">
        <Col md={5}>
          <Form.Label>Excel</Form.Label>
          <Form.Control
            type="file"
            accept=".xlsx"
            key={archivoClave}
            onChange={(evento) => setArchivo((evento.target as HTMLInputElement).files?.[0] ?? null)}
          />
        </Col>
        <Col md="auto">
          <Button disabled={cargandoExcel} onClick={() => void cargarExcel()}>
            {cargandoExcel ? 'Buscando precios…' : 'Cargar en la cotización'}
          </Button>
        </Col>
      </Row>
      <h2 className="h4">Productos</h2>
      <Table hover size="sm" className="catalogo-tabla">
        <thead>
          <tr>
            <th>Producto</th>
            <th>Ciudad</th>
            <th className="text-end">Precio final</th>
            <th>Cantidad</th>
            <th className="text-end">Subtotal</th>
            <th />
          </tr>
        </thead>
        <tbody>
          {carrito.map((linea) => (
            <tr key={linea.clave}>
              <td>
                <div>{linea.nombre}</div>
                <small className="text-secondary">
                  {linea.ean}
                  {linea.fechaDato ? ` · dato ${fecha(linea.fechaDato)}` : ''}
                  {linea.enlace && (
                    <>
                      {' · '}
                      <a href={linea.enlace} target="_blank" rel="noreferrer">ver en Homecenter</a>
                    </>
                  )}
                </small>
              </td>
              <td>{linea.ciudad}</td>
              <td className="text-end">{dinero(linea.precio)}</td>
              <td style={{ width: 110 }}>
                <Form.Control
                  size="sm"
                  value={String(linea.cantidad)}
                  onChange={(evento) => {
                    const cantidad = Number(evento.target.value)
                    if (!Number.isFinite(cantidad) || cantidad <= 0) return
                    setCarrito((actual) => actual.map((item) => item.clave === linea.clave ? { ...item, cantidad } : item))
                  }}
                />
              </td>
              <td className="text-end">{dinero(linea.precio * linea.cantidad)}</td>
              <td>
                <Button
                  size="sm"
                  variant="outline-danger"
                  onClick={() => setCarrito((actual) => actual.filter((item) => item.clave !== linea.clave))}
                >
                  Quitar
                </Button>
              </td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th colSpan={4} className="text-end">Total</th>
            <th className="text-end">{dinero(total)}</th>
            <th />
          </tr>
        </tfoot>
      </Table>
      <Row className="g-2 align-items-end">
        <Col md={5}>
          <Form.Label>Nombre de la cotización</Form.Label>
          <Form.Control value={nombreCotizacion} onChange={(evento) => setNombreCotizacion(evento.target.value)} />
        </Col>
        <Col md="auto">
          <Button onClick={() => void guardarCotizacion()} disabled={carrito.length === 0}>Guardar cotización</Button>
        </Col>
        {carrito.length > 0 && (
          <Col md="auto">
            <Button variant="outline-secondary" onClick={() => setCarrito([])}>Vaciar carrito</Button>
          </Col>
        )}
      </Row>
    </section>
  )
}
