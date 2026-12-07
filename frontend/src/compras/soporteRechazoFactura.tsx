import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { Button, Col, Form, Row, Table } from 'react-bootstrap'
import { dinero, fecha, hoyIso } from '../actas/formato'
import {
  acreditadoPorLinea,
  armarSolicitudNota,
  bloqueSoporte,
  leerImporte,
  textoFiltroSinSoporte,
  totalesNota,
  valorFacturadoLinea,
  type CandidataReemplazo,
  type SolicitudNotaCredito,
} from './notaCredito'

type LineaFacturaSoporte = {
  id: number
  insumo: string
  descripcion: string
  cantidad: number
  precio: number
  subtotal: number
}

export type FacturaParaSoporte = {
  estado?: string | null
  soporteRechazo?: string | null
  notaCreditoTotalSobreAprobada?: boolean
  subtotalDocumento?: number
  iva?: number
  reemplazadaPor?: { id: number; numero: string } | null
  notasCredito?: { id: number; numero: string; fecha: string; total: number }[] | null
  detalles: LineaFacturaSoporte[]
}

type NotaRegistrada = {
  detalles: { facturaDetalleId: number; cantidad: number; valor: number }[]
}

export function BloqueSoporteRechazo({
  factura,
  administrador,
  guardando,
  error,
  notas = [],
  candidatas = [],
  cargandoCandidatas = false,
  vistaInicial = 'resumen',
  ciclo = 0,
  alRegistrar,
  alReemplazar,
  alAbrirReemplazo,
  alLimpiarError,
}: {
  factura: FacturaParaSoporte
  administrador: boolean
  guardando: boolean
  error: string | null
  notas?: NotaRegistrada[]
  candidatas?: CandidataReemplazo[]
  cargandoCandidatas?: boolean
  vistaInicial?: 'resumen' | 'nota' | 'reemplazo'
  ciclo?: number
  alRegistrar: (solicitud: SolicitudNotaCredito) => void
  alReemplazar: (facturaNuevaId: number) => void
  alAbrirReemplazo: () => void
  alLimpiarError: () => void
}) {
  const decision = bloqueSoporte({
    estado: factura.estado,
    soporteRechazo: factura.soporteRechazo,
    administrador,
  })
  useEffect(() => {
    if (typeof document === 'undefined' || window.location.hash !== '#soporte-rechazo') return
    document.getElementById('soporte-rechazo')?.scrollIntoView({ block: 'start' })
  }, [factura])
  const [vista, setVista] = useState(vistaInicial)
  const [numero, setNumero] = useState('')
  const [fechaNota, setFechaNota] = useState(hoyIso())
  const [cufe, setCufe] = useState('')
  const [cantidades, setCantidades] = useState<Record<number, string>>({})
  const [valores, setValores] = useState<Record<number, string>>({})
  const [reemplazoId, setReemplazoId] = useState('')
  const [errorLocal, setErrorLocal] = useState<string | null>(null)
  const acreditado = acreditadoPorLinea(notas)
  const lineas = factura.detalles.map((detalle) => {
    const previo = acreditado.get(detalle.id)
    return {
      ...detalle,
      valorFacturado: valorFacturadoLinea(detalle.cantidad, detalle.precio, detalle.subtotal),
      cantidadYaAcreditada: previo?.cantidad ?? 0,
      valorYaAcreditado: previo?.valor ?? 0,
    }
  })
  const totales = totalesNota(
    lineas.map((linea) => leerImporte(valores[linea.id] ?? '') ?? 0),
    { subtotal: factura.subtotalDocumento ?? 0, iva: factura.iva ?? 0 },
  )
  const cicloVisto = useRef(ciclo)

  useEffect(() => {
    if (cicloVisto.current === ciclo) {
      return
    }

    cicloVisto.current = ciclo
    setVista('resumen')
    setErrorLocal(null)
    setNumero('')
    setCufe('')
    setCantidades({})
    setValores({})
    setReemplazoId('')
  }, [ciclo])

  if (!decision.visible && !factura.notaCreditoTotalSobreAprobada) {
    return null
  }

  if (!decision.visible) {
    return (
      <div className="mb-3" id="soporte-rechazo">
        <p className="mb-1">Anulada por nota crédito</p>
        <ListaNotas notas={factura.notasCredito} />
      </div>
    )
  }

  const aviso = errorLocal || error

  function abrirNota() {
    setErrorLocal(null)
    alLimpiarError()
    setVista('nota')
  }

  function abrirReemplazo() {
    setErrorLocal(null)
    alLimpiarError()
    alAbrirReemplazo()
    setVista('reemplazo')
  }

  function guardarNota() {
    const resultado = armarSolicitudNota({
      numero,
      fecha: fechaNota,
      cufe,
      subtotalDocumento: factura.subtotalDocumento ?? 0,
      ivaDocumento: factura.iva ?? 0,
      lineas: lineas.map((linea) => ({
        facturaDetalleId: linea.id,
        cantidadTexto: cantidades[linea.id] ?? '',
        valorTexto: valores[linea.id] ?? '',
        cantidadFacturada: linea.cantidad,
        valorFacturado: linea.valorFacturado,
        cantidadYaAcreditada: linea.cantidadYaAcreditada,
        valorYaAcreditado: linea.valorYaAcreditado,
      })),
    })
    if ('error' in resultado) {
      setErrorLocal(resultado.error)
      return
    }

    setErrorLocal(null)
    alRegistrar(resultado.solicitud)
  }

  function guardarReemplazo() {
    const id = Number(reemplazoId)
    if (!Number.isInteger(id) || id <= 0) {
      setErrorLocal('Seleccione la factura de reemplazo.')
      return
    }

    setErrorLocal(null)
    alReemplazar(id)
  }

  return (
    <div className="mb-3" id="soporte-rechazo">
      <h2 className="h5">Soporte del rechazo</h2>
      <p id="soporte-estado" className="mb-2">Estado: {decision.etiqueta}</p>
      {factura.reemplazadaPor && (
        <p className="mb-2">
          Reemplazada por{' '}
          <Link to={`/facturas/${factura.reemplazadaPor.id}`}>factura {factura.reemplazadaPor.numero}</Link>
        </p>
      )}
      <ListaNotas notas={factura.notasCredito} />
      {vista === 'resumen' && decision.puedeRegistrar && (
        <div className="catalogo-acciones">
          <Button type="button" id="soporte-registrar" disabled={guardando} onClick={abrirNota}>
            Registrar nota crédito
          </Button>
          {decision.puedeReemplazar && (
            <Button type="button" variant="outline-primary" id="soporte-reemplazar" disabled={guardando} onClick={abrirReemplazo}>
              Marcar reemplazo
            </Button>
          )}
        </div>
      )}
      {vista === 'nota' && (
        <div className="mt-3">
          <Row className="g-3">
            <Col md={4}>
              <Form.Group controlId="nota-credito-numero">
                <Form.Label>Número</Form.Label>
                <Form.Control value={numero} maxLength={40} onChange={(evento) => setNumero(evento.target.value)} />
              </Form.Group>
            </Col>
            <Col md={4}>
              <Form.Group controlId="nota-credito-fecha">
                <Form.Label>Fecha</Form.Label>
                <Form.Control type="date" value={fechaNota} onChange={(evento) => setFechaNota(evento.target.value)} />
              </Form.Group>
            </Col>
            <Col md={4}>
              <Form.Group controlId="nota-credito-cufe">
                <Form.Label>CUFE (opcional)</Form.Label>
                <Form.Control value={cufe} maxLength={96} onChange={(evento) => setCufe(evento.target.value)} />
              </Form.Group>
            </Col>
          </Row>
          <Table hover size="sm" className="mt-3 mb-2">
            <thead>
              <tr>
                <th>Material</th>
                <th className="text-end">Facturado</th>
                <th className="text-end">Cantidad a acreditar</th>
                <th className="text-end">Valor a acreditar</th>
              </tr>
            </thead>
            <tbody>
              {lineas.map((linea) => {
                const cantidadDisponible = Math.max(0, linea.cantidad - linea.cantidadYaAcreditada)
                const valorDisponible = Math.max(0, linea.valorFacturado - linea.valorYaAcreditado)
                return (
                  <tr key={linea.id}>
                    <td>{linea.descripcion || linea.insumo}</td>
                    <td className="text-end">
                      {cantidadDisponible} · {dinero(valorDisponible, 2)}
                    </td>
                    <td>
                      <Form.Control
                        id={`nota-credito-cantidad-${linea.id}`}
                        value={cantidades[linea.id] ?? ''}
                        inputMode="decimal"
                        onChange={(evento) => setCantidades({ ...cantidades, [linea.id]: evento.target.value })}
                      />
                    </td>
                    <td>
                      <Form.Control
                        id={`nota-credito-valor-${linea.id}`}
                        value={valores[linea.id] ?? ''}
                        inputMode="decimal"
                        onChange={(evento) => setValores({ ...valores, [linea.id]: evento.target.value })}
                      />
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </Table>
          <p id="nota-credito-totales" className="mb-2">
            Subtotal {dinero(totales.subtotal, 2)} · IVA {dinero(totales.iva, 2)} · Total {dinero(totales.total, 2)}
          </p>
          {aviso && <p id="nota-credito-error" className="text-danger">{aviso}</p>}
          <div className="catalogo-acciones">
            <Button type="button" id="nota-credito-guardar" disabled={guardando} onClick={guardarNota}>
              Guardar nota crédito
            </Button>
            <Button type="button" variant="outline-secondary" disabled={guardando} onClick={() => setVista('resumen')}>
              Cancelar
            </Button>
          </div>
        </div>
      )}
      {vista === 'reemplazo' && (
        <div className="mt-3">
          <Form.Group controlId="factura-reemplazo">
            <Form.Label>Factura del mismo proveedor y las mismas órdenes de compra</Form.Label>
            <Form.Select value={reemplazoId} disabled={cargandoCandidatas} onChange={(evento) => setReemplazoId(evento.target.value)}>
              <option value="">{cargandoCandidatas ? 'Cargando facturas…' : 'Seleccione la factura'}</option>
              {candidatas.map((candidata) => (
                <option key={candidata.id} value={candidata.id}>
                  {candidata.numero}{candidata.ordenCompra ? ` · ${candidata.ordenCompra}` : ''}
                </option>
              ))}
            </Form.Select>
          </Form.Group>
          {!cargandoCandidatas && candidatas.length === 0 && (
            <p className="mt-2 mb-0">No hay otra factura del mismo proveedor y las mismas órdenes de compra.</p>
          )}
          {aviso && <p id="nota-credito-error" className="text-danger mt-2">{aviso}</p>}
          <div className="catalogo-acciones mt-3">
            <Button type="button" id="reemplazo-guardar" disabled={guardando || cargandoCandidatas} onClick={guardarReemplazo}>
              Marcar reemplazo
            </Button>
            <Button type="button" variant="outline-secondary" disabled={guardando} onClick={() => setVista('resumen')}>
              Cancelar
            </Button>
          </div>
        </div>
      )}
    </div>
  )
}

function ListaNotas({ notas }: { notas: FacturaParaSoporte['notasCredito'] }) {
  if (!notas || notas.length === 0) {
    return null
  }

  return (
    <ul className="mb-2">
      {notas.map((nota) => (
        <li key={nota.id}>{nota.numero} · {fecha(nota.fecha)} · {dinero(nota.total, 2)}</li>
      ))}
    </ul>
  )
}

export function FiltroSinSoporte({ activo, alCambiar }: { activo: boolean; alCambiar: (valor: boolean) => void }) {
  return (
    <Form.Check
      id="facturas-sin-soporte"
      label={textoFiltroSinSoporte}
      checked={activo}
      onChange={(evento) => alCambiar(evento.target.checked)}
    />
  )
}
