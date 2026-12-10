import { lazy, Suspense } from 'react'
import { Navigate, Route, Routes, useLocation, useParams } from 'react-router-dom'
import { esAdministrador } from './auth/perfiles'
import { RutaPrivada } from './auth/RutaPrivada'
import { useSesion } from './auth/contextoSesion'
import { catalogos } from './catalogos/definiciones'
import { Layout } from './componentes/Layout'
import { lazyConReintento } from './lazyConReintento'

const Login = lazyConReintento(() => import('./paginas/Login').then((modulo) => ({ default: modulo.Login })))
const Dashboard = lazy(() => import('./paginas/Dashboard').then((modulo) => ({ default: modulo.Dashboard })))
const CatalogoCrud = lazy(() =>
  import('./componentes/CatalogoCrud').then((modulo) => ({ default: modulo.CatalogoCrud })),
)
const MaterialesProveedor = lazy(() =>
  import('./paginas/MaterialesProveedor').then((modulo) => ({ default: modulo.MaterialesProveedor })),
)
const CargueProductos = lazy(() =>
  import('./paginas/CargueProductos').then((modulo) => ({ default: modulo.CargueProductos })),
)
const ListadoActas = lazy(() =>
  import('./paginas/ListadoActas').then((modulo) => ({ default: modulo.ListadoActas })),
)
const TomaActas = lazy(() => import('./paginas/TomaActas').then((modulo) => ({ default: modulo.TomaActas })))
const ReporteActas = lazy(() =>
  import('./paginas/ReporteActas').then((modulo) => ({ default: modulo.ReporteActas })),
)
const ReporteConceptos = lazy(() =>
  import('./paginas/ReporteMateriales').then((modulo) => ({ default: modulo.ReporteConceptos })),
)
const ReporteMateriales = lazy(() =>
  import('./paginas/ReporteMateriales').then((modulo) => ({ default: modulo.ReporteMateriales })),
)
const ListadoFacturas = lazy(() =>
  import('./paginas/ListadoFacturas').then((modulo) => ({ default: modulo.ListadoFacturas })),
)
const TomaFacturas = lazy(() =>
  import('./paginas/TomaFacturas').then((modulo) => ({ default: modulo.TomaFacturas })),
)
const ReporteFacturas = lazy(() =>
  import('./paginas/ReporteFacturas').then((modulo) => ({ default: modulo.ReporteFacturas })),
)
const Usuarios = lazy(() => import('./paginas/Usuarios').then((modulo) => ({ default: modulo.Usuarios })))
const Auditoria = lazy(() => import('./paginas/Auditoria').then((modulo) => ({ default: modulo.Auditoria })))
const CambiarContrasena = lazy(() =>
  import('./paginas/CambiarContrasena').then((modulo) => ({ default: modulo.CambiarContrasena })),
)
const Presupuestos = lazy(() => import('./paginas/Presupuestos').then((modulo) => ({ default: modulo.Presupuestos })))
const EditorPresupuesto = lazy(() =>
  import('./paginas/EditorPresupuesto').then((modulo) => ({ default: modulo.EditorPresupuesto })),
)
const SeguimientoPresupuesto = lazy(() =>
  import('./paginas/SeguimientoPresupuesto').then((modulo) => ({ default: modulo.SeguimientoPresupuesto })),
)
const InsumosPresupuesto = lazy(() =>
  import('./paginas/InsumosPresupuesto').then((modulo) => ({ default: modulo.InsumosPresupuesto })),
)
const ManoObraPresupuesto = lazy(() =>
  import('./paginas/ManoObraPresupuesto').then((modulo) => ({ default: modulo.ManoObraPresupuesto })),
)
const Apus = lazy(() => import('./paginas/Apus').then((modulo) => ({ default: modulo.Apus })))
const ListadoOrdenesCompra = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.ListadoOrdenesCompra })))
const EditorOrdenCompra = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.EditorOrdenCompra })))
const PendientesRecepcion = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.PendientesRecepcion })))
const TomaRecepcion = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.TomaRecepcion })))
const FacturasElectronicas = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.FacturasElectronicas })))
const ImportarFacturaElectronica = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.ImportarFacturaElectronica })))
const ParametrosCompras = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.ParametrosCompras })))
const ListasPrecio = lazy(() => import('./paginas/PaginasCompras').then((modulo) => ({ default: modulo.ListasPrecio })))
const ImportacionesMpsi = lazy(() => import('./paginas/ImportacionesMpsi').then((modulo) => ({ default: modulo.ImportacionesMpsi })))
const SincronizacionMovil = lazyConReintento(() =>
  import('./paginas/SincronizacionMovil').then((modulo) => ({ default: modulo.SincronizacionMovil })),
)
const Pricing = lazy(() => import('./paginas/Pricing').then((modulo) => ({ default: modulo.Pricing })))
const NuevaCotizacionPricing = lazy(() => import('./paginas/Pricing').then((modulo) => ({ default: modulo.NuevaCotizacionPricing })))
const DetalleCotizacionPricing = lazy(() => import('./paginas/Pricing').then((modulo) => ({ default: modulo.DetalleCotizacionPricing })))

function Inicio() {
  const { sesion } = useSesion()
  if (sesion?.tipoUsuario === 'Almacenista') {
    return <Navigate to="/compras/recepciones" replace />
  }

  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/actas" replace />
  }

  return <Dashboard />
}

function PaginaNuevaActa() {
  const { sesion } = useSesion()
  const estado = useLocation().state as { nueva?: unknown } | null
  const marca = typeof estado?.nueva === 'number' ? estado.nueva : 0
  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/actas" replace />
  }

  return <TomaActas key={marca || 'borrador'} />
}

function PaginaActa() {
  const { numero } = useParams()
  return <TomaActas key={numero} />
}

function PaginaNuevaFactura() {
  const { sesion } = useSesion()
  if (!esAdministrador(sesion?.tipoUsuario)) {
    return <Navigate to="/facturas" replace />
  }

  return <TomaFacturas />
}

export function App() {
  return (
    <Suspense fallback={<p className="cargando-pagina">Cargando…</p>}>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route element={<RutaPrivada />}>
          <Route element={<Layout />}>
            <Route path="/" element={<Inicio />} />
            {catalogos.map((catalogo) => (
              <Route
                key={catalogo.recurso}
                path={catalogo.ruta}
                element={<CatalogoCrud key={catalogo.recurso} configuracion={catalogo} />}
              />
            ))}
            <Route path="admin/materiales" element={<Navigate to="/presupuesto/insumos" replace />} />
            <Route path="admin/proveedores-materiales" element={<MaterialesProveedor />} />
            <Route path="admin/cargue-productos" element={<CargueProductos />} />
            <Route path="admin/usuarios" element={<Usuarios />} />
            <Route path="admin/auditoria" element={<Auditoria />} />
            <Route path="cuenta/contrasena" element={<CambiarContrasena />} />
            <Route path="actas" element={<ListadoActas />} />
            <Route path="actas/nueva" element={<PaginaNuevaActa />} />
            <Route path="actas/:numero" element={<PaginaActa />} />
            <Route path="informes/actas" element={<ReporteActas />} />
            <Route path="informes/materiales" element={<ReporteMateriales />} />
            <Route path="informes/conceptos" element={<ReporteConceptos />} />
            <Route path="informes/facturas" element={<ReporteFacturas />} />
            <Route path="facturas" element={<ListadoFacturas />} />
            <Route path="facturas/nueva" element={<PaginaNuevaFactura />} />
            <Route path="facturas/:id" element={<TomaFacturas />} />
            <Route path="presupuestos" element={<Presupuestos />} />
            <Route path="presupuestos/:id/seguimiento" element={<SeguimientoPresupuesto />} />
            <Route path="presupuestos/:id" element={<EditorPresupuesto />} />
            <Route path="presupuesto/insumos" element={<InsumosPresupuesto />} />
            <Route path="presupuesto/mano-obra" element={<ManoObraPresupuesto />} />
            <Route path="presupuesto/apu/:id" element={<Apus />} />
            <Route path="presupuesto/apu" element={<Apus />} />
            <Route path="compras/ordenes" element={<ListadoOrdenesCompra />} />
            <Route path="compras/ordenes/nueva" element={<EditorOrdenCompra />} />
            <Route path="compras/ordenes/:id" element={<EditorOrdenCompra />} />
            <Route path="compras/recepciones" element={<PendientesRecepcion />} />
            <Route path="compras/recepciones/:ordenId" element={<TomaRecepcion />} />
            <Route path="compras/facturas-electronicas" element={<FacturasElectronicas />} />
            <Route path="compras/facturas-electronicas/:referencia" element={<ImportarFacturaElectronica />} />
            <Route path="compras/pricing" element={<Pricing />} />
            <Route path="compras/pricing/nueva" element={<NuevaCotizacionPricing />} />
            <Route path="compras/pricing/:id" element={<DetalleCotizacionPricing />} />
            <Route path="admin/parametros-compras" element={<ParametrosCompras />} />
            <Route path="admin/sincronizacion-movil" element={<SincronizacionMovil />} />
            <Route path="admin/listas-precio" element={<ListasPrecio />} />
            <Route path="mpsi/importaciones" element={<ImportacionesMpsi />} />
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/login" replace />} />
      </Routes>
    </Suspense>
  )
}
