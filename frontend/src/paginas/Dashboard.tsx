import { useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button, Col, Row } from 'react-bootstrap'
import Swal from 'sweetalert2'
import { descargarDashboard } from '../api/archivos'
import { mensajeDeError, mensajeError } from '../api/cliente'
import { useDashboard } from '../api/dashboard'
import { CalidadDatos } from '../dashboard/CalidadDatos'
import { FiltrosDashboard } from '../dashboard/FiltrosDashboard'
import { GraficoConceptos } from '../dashboard/GraficoConceptos'
import { GraficoPareto } from '../dashboard/GraficoPareto'
import { GraficoPrecio } from '../dashboard/GraficoPrecio'
import { GraficoRanking } from '../dashboard/GraficoRanking'
import { GraficoTendencia } from '../dashboard/GraficoTendencia'
import { TablaAlertas } from '../dashboard/TablaAlertas'
import { TarjetaKpi } from '../dashboard/TarjetaKpi'
import { leerFiltro, periodoAnteriorTexto, escribirFiltro, type FiltroDashboard } from '../dashboard/filtroUrl'
import { codigoKpiRechazosMovil, rutaSincronizacionMovil } from '../movil/rechazosMovil'

const sentido: Record<string, boolean> = {
  K1: true,
  K2: true,
  K3: true,
  K4: true,
  K5: false,
  K6: false,
  K7: false,
  K8: false,
  K9: true,
  K10: false,
  K11: false,
  K12: false,
  K13: false,
}

export function Dashboard() {
  const [params, setParams] = useSearchParams()
  const filtro = useMemo(() => leerFiltro(params), [params])
  const consulta = useDashboard(filtro)
  const [exportando, setExportando] = useState(false)
  const datos = consulta.data
  const actas = datos?.kpis.find((kpi) => kpi.codigo === 'K2')?.valor ?? 0
  const revisadasSinCerrar = datos?.kpis.find((kpi) => kpi.codigo === 'K12')
  const rechazosMovil = datos?.kpis.find((kpi) => kpi.codigo === codigoKpiRechazosMovil)
  const kpisPeriodo = datos?.kpis.filter((kpi) => kpi.codigo !== 'K12' && kpi.codigo !== codigoKpiRechazosMovil) ?? []

  useEffect(() => {
    const escrito = escribirFiltro(filtro)
    if (params.toString() !== escrito.toString()) {
      setParams(escrito, { replace: true })
    }
  }, [filtro, params, setParams])

  function actualizar(siguiente: FiltroDashboard) {
    setParams(escribirFiltro(siguiente), { replace: true })
  }

  async function exportar() {
    setExportando(true)
    try {
      await descargarDashboard({
        desde: filtro.desde,
        hasta: filtro.hasta,
        construccionId: filtro.construccionId > 0 ? filtro.construccionId : undefined,
        contratistaId: filtro.contratistaId > 0 ? filtro.contratistaId : undefined,
        arquitectoId: filtro.arquitectoId > 0 ? filtro.arquitectoId : undefined,
        revisorId: filtro.revisorId > 0 ? filtro.revisorId : undefined,
        estado: filtro.estado || undefined,
      })
    } catch (error) {
      await Swal.fire({ title: '¡Error!', text: await mensajeDeError(error), icon: 'error' })
    } finally {
      setExportando(false)
    }
  }

  return (
    <div className="dashboard">
      <h1>Inicio</h1>
      <div className="tablero-encabezado">
        <div>
          <h2>Tablero</h2>
          <p>Resumen de las actas del período, comparado con el período anterior equivalente.</p>
        </div>
        <Button type="button" className="btn-exportar" onClick={() => void exportar()} disabled={exportando}>
          {exportando ? 'Exportando…' : 'Exportar'}
        </Button>
      </div>
      <FiltrosDashboard filtro={filtro} alCambiar={actualizar} />
      {consulta.isLoading ? <Esqueleto /> : null}
      {consulta.isError ? <p className="dashboard-vacio">{mensajeError(consulta.error)}</p> : null}
      {revisadasSinCerrar || rechazosMovil ? (
        <Row className="g-3 mb-3">
          {revisadasSinCerrar ? (
            <Col xs={12} sm={6} lg={3}>
              <TarjetaKpi
                kpi={revisadasSinCerrar}
                mayorEsMejor={sentido.K12}
                periodoAnterior={periodoAnteriorTexto(datos?.desdeAnterior ?? '', datos?.hastaAnterior ?? '')}
              />
            </Col>
          ) : null}
          {rechazosMovil ? (
            <Col xs={12} sm={6} lg={3}>
              <TarjetaKpi
                kpi={rechazosMovil}
                mayorEsMejor={sentido.K13}
                periodoAnterior={periodoAnteriorTexto(datos?.desdeAnterior ?? '', datos?.hastaAnterior ?? '')}
                enlace={rutaSincronizacionMovil}
                textoEnlace="Ver rechazos del celular"
              />
            </Col>
          ) : null}
        </Row>
      ) : null}
      {datos && actas === 0 ? (
        <p className="dashboard-vacio">
          No hay actas en el rango. Ajusta los filtros o registra una en <Link to="/actas/nueva">Toma de actas</Link>.
        </p>
      ) : null}
      {datos && actas > 0 ? (
        <>
          <Row className="g-3 mb-3">
            {kpisPeriodo.slice(0, 4).map((kpi) => (
              <Col key={kpi.codigo} xs={12} sm={6} lg={3}>
                <TarjetaKpi
                  kpi={kpi}
                  mayorEsMejor={sentido[kpi.codigo] ?? true}
                  periodoAnterior={periodoAnteriorTexto(datos.desdeAnterior, datos.hastaAnterior)}
                />
              </Col>
            ))}
          </Row>
          <Row className="g-3 mb-3">
            {kpisPeriodo.slice(4).map((kpi) => (
              <Col key={kpi.codigo} xs={12} sm={6} lg={3}>
                <TarjetaKpi
                  kpi={kpi}
                  mayorEsMejor={sentido[kpi.codigo] ?? false}
                  periodoAnterior={periodoAnteriorTexto(datos.desdeAnterior, datos.hastaAnterior)}
                />
              </Col>
            ))}
          </Row>
          <Row className="g-3 mb-3">
            <Col xs={12}>
              <GraficoTendencia puntos={datos.tendencia} />
            </Col>
            <Col xs={12} lg={6}>
              <GraficoRanking
                titulo="Top construcciones por valor"
                filas={datos.topConstrucciones}
                alElegir={(construccionId) => actualizar({ ...filtro, construccionId })}
              />
            </Col>
            <Col xs={12} lg={6}>
              <GraficoPareto
                filas={datos.contratistas}
                alElegir={(contratistaId) => actualizar({ ...filtro, contratistaId })}
              />
            </Col>
            <Col xs={12} lg={6}>
              <GraficoConceptos filas={datos.conceptos} />
            </Col>
            <Col xs={12} lg={6}>
              <div className="d-grid gap-3">
                <GraficoRanking titulo="Carga por arquitecto" filas={datos.arquitectos} />
                <GraficoRanking titulo="Carga por revisor" filas={datos.revisores} />
              </div>
            </Col>
            <Col xs={12}>
              <TablaAlertas
                key={filtro.desde + filtro.hasta + filtro.construccionId + filtro.contratistaId + filtro.arquitectoId + filtro.revisorId + filtro.estado}
                filtro={filtro}
                alFiltrarConstruccion={(construccionId) => actualizar({ ...filtro, construccionId })}
              />
            </Col>
            <Col xs={12} lg={8}>
              <GraficoPrecio desde={filtro.desde} hasta={filtro.hasta} estado={filtro.estado} />
            </Col>
            <Col xs={12} lg={4}>
              <CalidadDatos calidad={datos.calidad} />
            </Col>
          </Row>
        </>
      ) : null}
    </div>
  )
}

function Esqueleto() {
  return (
    <Row className="g-3 mb-3">
      {Array.from({ length: 8 }, (_, indice) => (
        <Col key={indice} xs={12} sm={6} lg={3}>
          <div className="kpi-tarjeta kpi-esqueleto" />
        </Col>
      ))}
    </Row>
  )
}
