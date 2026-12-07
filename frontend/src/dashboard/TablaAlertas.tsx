import { useState } from 'react'
import { useQueries } from '@tanstack/react-query'
import { Button, Col, Form, Row, Table } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { abrirPdf } from '../api/archivos'
import { mensajeDeError } from '../api/cliente'
import { claveAlertas, pedirAlertas, useAlertas } from '../api/dashboard'
import { opcionA10 } from './alertaA10'
import {
  codigosCompras,
  codigosDelGrupo,
  grupoActas,
  grupoAlerta,
  grupoCompras,
  grupoPresupuesto,
  opcionAlertaCompra,
  ordenarComoTablero,
  sumarTotales,
  textoConteoCompras,
} from './alertasCompras'
import { FilaAlerta } from './FilaAlerta'
import type { FiltroDashboard } from './filtroUrl'

const notaA2 =
  'El precio de un ítem del acta puede incluir mano de obra. A2 es una referencia para negociar, no un sobrecosto confirmado.'

const opcionesTipo = [
  { grupo: grupoActas, value: 'A1', label: 'A1 Precio sobre referencia' },
  { grupo: grupoActas, value: 'A2', label: 'A2 Precio sobre lista' },
  { grupo: grupoActas, value: 'A3', label: 'A3 Posible doble cobro' },
  { grupo: grupoActas, value: 'A4', label: 'A4 Obra sin actividad' },
  { grupo: grupoActas, value: 'A5', label: 'A5 Acta registrada tarde' },
  { grupo: grupoPresupuesto, value: 'A6', label: 'A6 Precio sobre presupuesto' },
  { grupo: grupoPresupuesto, value: 'A7', label: 'A7 Sobre-ejecución' },
  { grupo: grupoPresupuesto, value: 'A8', label: 'A8 Ejecutado no presupuestado' },
  { grupo: grupoPresupuesto, value: 'A10', label: opcionA10 },
  ...codigosCompras.map((codigo) => ({ grupo: grupoCompras, value: codigo, label: opcionAlertaCompra(codigo) })),
]

type Propiedades = {
  filtro: FiltroDashboard
  alFiltrarConstruccion: (id: number) => void
}

export function TablaAlertas({ filtro, alFiltrarConstruccion }: Propiedades) {
  const [grupo, setGrupo] = useState('')
  const [tipo, setTipo] = useState('')
  const [severidad, setSeveridad] = useState('')
  const [pagina, setPagina] = useState(1)
  const listaPorGrupo = grupo !== '' && tipo === ''
  const consulta = useAlertas(filtro, tipo, severidad, pagina, !listaPorGrupo)
  const consultasGrupo = useQueries({
    queries: (listaPorGrupo ? codigosDelGrupo(grupo) : []).map((codigo) => ({
      queryKey: claveAlertas(filtro, codigo, severidad, pagina),
      queryFn: () => pedirAlertas(filtro, codigo, severidad, pagina),
    })),
  })
  const consultasCompras = useQueries({
    queries: codigosCompras.map((codigo) => ({
      queryKey: claveAlertas(filtro, codigo, severidad, 1),
      queryFn: () => pedirAlertas(filtro, codigo, severidad, 1),
    })),
  })
  const datos = consulta.data
  const conteoListo = consultasCompras.every((item) => item.data)
  const conteoCompras = sumarTotales(consultasCompras.flatMap((item) => (item.data ? [item.data] : [])))
  const alertasGrupo = ordenarComoTablero(consultasGrupo.flatMap((item) => item.data?.alertas ?? []))
  const alertas = listaPorGrupo ? alertasGrupo : (datos?.alertas ?? [])
  const cargando = listaPorGrupo ? consultasGrupo.some((item) => item.isLoading) : consulta.isLoading
  const totalGrupo = sumarTotales(consultasGrupo.flatMap((item) => (item.data ? [item.data] : [])))
  const tamanoGrupo = consultasGrupo.find((item) => item.data)?.data?.tamano ?? 20
  const hayMasGrupo = consultasGrupo.some((item) => item.data && pagina * item.data.tamano < item.data.total)

  async function abrir(numero: number) {
    const ventana = window.open('about:blank', '_blank')
    try {
      await abrirPdf(numero, ventana)
    } catch (error) {
      ventana?.close()
      await Swal.fire({ title: '¡Error!', text: await mensajeDeError(error), icon: 'error' })
    }
  }

  return (
    <section className="catalogo-panel" id="alertas">
      <h2>
        Requiere atención
        <span className="alerta-conteo-compras">{conteoListo ? textoConteoCompras(conteoCompras) : 'Compras …'}</span>
      </h2>
      <Row className="g-2 mb-3">
        <Col sm={6} md={3}>
          <Form.Select
            aria-label="Grupo de alertas"
            value={grupo}
            onChange={(evento) => {
              const siguiente = evento.target.value
              setGrupo(siguiente)
              setPagina(1)
              if (tipo && siguiente && grupoAlerta(tipo) !== siguiente) setTipo('')
            }}
          >
            <option value="">Todos los grupos</option>
            <option value={grupoActas}>Actas</option>
            <option value={grupoPresupuesto}>Presupuesto</option>
            <option value={grupoCompras}>Compras</option>
          </Form.Select>
        </Col>
        <Col sm={6} md={3}>
          <Form.Select
            aria-label="Tipo de alerta"
            value={tipo}
            onChange={(evento) => {
              setTipo(evento.target.value)
              setPagina(1)
            }}
          >
            <option value="">Todos los tipos</option>
            {opcionesTipo
              .filter((opcion) => grupo === '' || opcion.grupo === grupo)
              .map((opcion) => (
                <option key={opcion.value} value={opcion.value}>
                  {opcion.label}
                </option>
              ))}
          </Form.Select>
        </Col>
        <Col sm={6} md={3}>
          <Form.Select
            aria-label="Severidad"
            value={severidad}
            onChange={(evento) => {
              setSeveridad(evento.target.value)
              setPagina(1)
            }}
          >
            <option value="">Todas las severidades</option>
            <option value="Alta">Alta</option>
            <option value="Media">Media</option>
            <option value="Baja">Baja</option>
          </Form.Select>
        </Col>
      </Row>
      <p className="nota-a2">{notaA2}</p>
      {cargando ? <p>Cargando alertas…</p> : null}
      <div className="table-responsive">
        <Table hover className="catalogo-tabla tabla-alertas">
          <thead>
            <tr>
              <th className="alerta-tipo">Tipo</th>
              <th className="alerta-severidad">Severidad</th>
              <th>Alerta</th>
              <th className="alerta-construccion">Construcción</th>
              <th className="alerta-impacto">Impacto</th>
              <th className="alerta-acta">Origen</th>
            </tr>
          </thead>
          <tbody>
            {alertas.map((alerta) => (
              <FilaAlerta
                key={`${alerta.tipo}-${alerta.ordenCompraId ?? ''}-${alerta.facturaId ?? ''}-${alerta.numeroActa ?? 'obra'}-${alerta.titulo}-${alerta.detalle}`}
                alerta={alerta}
                alFiltrarConstruccion={alFiltrarConstruccion}
                alAbrirActa={(numero) => void abrir(numero)}
              />
            ))}
          </tbody>
        </Table>
      </div>
      {!cargando && alertas.length === 0 ? <p>No hay alertas con ese filtro.</p> : null}
      {listaPorGrupo && (pagina > 1 || hayMasGrupo) ? (
        <div className="catalogo-acciones">
          <Button type="button" variant="outline-secondary" size="sm" disabled={pagina <= 1} onClick={() => setPagina((actual) => actual - 1)}>
            Anterior
          </Button>
          <span>
            Página {pagina}
            {tamanoGrupo > 0 ? ` · ${totalGrupo} en ${grupo}` : ''}
          </span>
          <Button type="button" variant="outline-secondary" size="sm" disabled={!hayMasGrupo} onClick={() => setPagina((actual) => actual + 1)}>
            Siguiente
          </Button>
        </div>
      ) : null}
      {!listaPorGrupo && datos && datos.total > datos.tamano ? (
        <div className="catalogo-acciones">
          <Button type="button" variant="outline-secondary" size="sm" disabled={pagina <= 1} onClick={() => setPagina((actual) => actual - 1)}>
            Anterior
          </Button>
          <span>
            Página {datos.pagina} de {Math.ceil(datos.total / datos.tamano)}
          </span>
          <Button
            type="button"
            variant="outline-secondary"
            size="sm"
            disabled={pagina * datos.tamano >= datos.total}
            onClick={() => setPagina((actual) => actual + 1)}
          >
            Siguiente
          </Button>
        </div>
      ) : null}
    </section>
  )
}
