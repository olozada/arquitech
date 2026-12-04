import { useState } from 'react'
import axios from 'axios'
import { useLocation, useNavigate, useParams } from 'react-router-dom'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import Swal from 'sweetalert2'
import { cliente, mensajeError } from '../api/cliente'
import { listarTodo } from '../api/pagina'
import { useSesion } from '../auth/contextoSesion'
import { esAdministrador, esRevisor, perfilDeNuevoItem } from '../auth/perfiles'
import type { ItemPresupuestoActa } from './lineaActa'
import { lineaVacia } from './lineaActa'
import { useCatalogo } from './useCatalogo'
import { borradorVacio, descartarBorradorActa, leerBorrador, marcaDeActaNueva, useBorradorActa, type LineaBorrador } from './useBorradorActa'
import type { ActaCreada } from '../api/actas'
import { avisar, construirLinea, lineaDesdeServidor, validarEncabezado, type ActaGuardada } from './lineaFormulario'
import { reabreRevision, totalesRevision } from './estadoRevision'
import { accionesEtapa, etapaBorrador, type EtapaActa } from './etapaActa'
import { esMensajeJustificacion } from './referenciaPrecio'
import type { AdvertenciaActa } from './advertenciasActa'

export function useTomaActa() {
  const { sesion } = useSesion()
  const administrador = esAdministrador(sesion?.tipoUsuario)
  const revisor = esRevisor(sesion?.tipoUsuario)
  const ubicacion = useLocation()
  const parametros = useParams()
  const navegar = useNavigate()
  const consultas = useQueryClient()
  const numeroRuta = Number(parametros.numero)
  const editando = Number.isInteger(numeroRuta) && numeroRuta > 0
  const marcaNueva = marcaDeActaNueva(ubicacion.state)
  const inicial = useState(() => (editando || marcaNueva ? borradorVacio() : leerBorrador()))[0]
  const [marcaAplicada, setMarcaAplicada] = useState(marcaNueva)
  const [fechaInicial, setFechaInicial] = useState(inicial.fechaInicial)
  const [fechaFinal, setFechaFinal] = useState(inicial.fechaFinal)
  const [arquitectoId, setArquitectoId] = useState(inicial.arquitectoId)
  const [revisorId, setRevisorId] = useState(inicial.revisorId)
  const [contratistaId, setContratistaId] = useState(inicial.contratistaId)
  const [observacion, setObservacion] = useState(inicial.observacion)
  const [detalles, setDetalles] = useState(inicial.detalles)
  const [numeroActa, setNumeroActa] = useState<number | null>(null)
  const [modalAbierto, setModalAbierto] = useState(false)
  const [lineaClave, setLineaClave] = useState<string | null>(null)
  const [linea, setLinea] = useState(lineaVacia)
  const [errorJustificacion, setErrorJustificacion] = useState<string | null>(null)
  const [guardando, setGuardando] = useState(false)
  const [etapa, setEtapa] = useState<EtapaActa>(etapaBorrador)
  const [comentarioDevolucion, setComentarioDevolucion] = useState<string | null>(null)
  const [version, setVersion] = useState('')
  const [conflicto, setConflicto] = useState(false)
  const [hidratada, setHidratada] = useState(!editando)
  const [pestana, setPestana] = useState<'acta' | 'historial'>('acta')
  const [advertencias, setAdvertencias] = useState<AdvertenciaActa[]>([])

  const arquitectos = useCatalogo('arquitectos')
  const revisores = useCatalogo('revisores')
  const contratistas = useCatalogo('contratistas')
  const construcciones = useCatalogo('construcciones')
  const conceptos = useCatalogo('conceptos')
  const unidades = useCatalogo('unidades-medida')
  const insumos = useQuery({
    queryKey: ['insumos-acta'],
    queryFn: async () => {
      const data = await listarTodo<{ id: number; codigo: string | null; descripcion: string; activo: boolean }>('/api/insumos')
      return data
        .filter((insumo) => insumo.activo)
        .map((insumo) => ({
          id: insumo.id,
          descripcion: insumo.codigo ? `${insumo.codigo} ${insumo.descripcion}` : insumo.descripcion,
          activo: true,
        }))
    },
  })
  const obraLinea = Number(linea.construccionId)
  const itemsPresupuesto = useQuery({
    queryKey: ['presupuesto-items-acta', obraLinea],
    enabled: modalAbierto && obraLinea > 0,
    queryFn: async () =>
      (await cliente.get<ItemPresupuestoActa[]>(`/api/presupuestos/items-acta?construccionId=${obraLinea}`)).data,
  })
  const actaConsulta = useQuery({
    queryKey: ['acta', numeroRuta],
    enabled: editando,
    staleTime: Infinity,
    queryFn: async () => (await cliente.get<ActaGuardada>(`/api/actas/${numeroRuta}`)).data,
  })

  useBorradorActa(editando, marcaNueva, marcaAplicada, {
    fechaInicial,
    fechaFinal,
    arquitectoId,
    revisorId,
    contratistaId,
    observacion,
    detalles,
  })

  const hayRechazo = detalles.some((item) => item.aprobado === false)
  const todosRechazados = detalles.length > 0 && detalles.every((item) => item.aprobado === false)
  const totales = totalesRevision(detalles)
  const total = totales.aprobado
  const pendiente = totales.pendiente

  function abrirNuevaLinea() {
    setLineaClave(null)
    setLinea(lineaVacia())
    setModalAbierto(true)
  }

  function abrirLinea(item: LineaBorrador) {
    setLineaClave(item.clave)
    setLinea({
      construccionId: String(item.construccionId),
      conceptoId: String(item.conceptoId),
      unidadMedidaId: item.unidadMedidaId ? String(item.unidadMedidaId) : '',
      insumoId: item.insumoId ? String(item.insumoId) : '',
      cantidad: String(item.cantidad),
      precio: String(item.precio),
      descripcion: item.descripcion,
      presupuestoItemId: item.presupuestoItemId ? String(item.presupuestoItemId) : '',
      justificacionPrecio: item.justificacionPrecio ?? '',
      noPresupuestado: item.noPresupuestado,
      motivoNoPresupuestado: item.motivoNoPresupuestado ?? '',
    })
    setModalAbierto(true)
  }

  function guardarLinea(superaReferencia = false) {
    const resultadoLinea = construirLinea(linea, construcciones.data, conceptos.data, unidades.data, insumos.data, itemsPresupuesto.data)
    if (!resultadoLinea.ok) {
      void avisar(resultadoLinea.error)
      return
    }

    const construida = { ...resultadoLinea.linea, superaReferencia }
    setErrorJustificacion(null)
    const tipo = perfilDeNuevoItem(sesion?.tipoUsuario)

    setNumeroActa(null)
    setDetalles((actual) =>
      lineaClave
        ? actual.map((item) =>
            item.clave === lineaClave
              ? {
                  ...construida,
                  clave: lineaClave,
                  id: item.id,
                  tipoUsuarioId: item.tipoUsuarioId,
                  tipoUsuario: item.tipoUsuario,
                  aprobado: reabreRevision(item, construida) ? null : item.aprobado,
                }
              : item,
          )
        : [...actual, { ...construida, clave: crypto.randomUUID(), id: null, tipoUsuarioId: tipo.id, tipoUsuario: tipo.nombre }],
    )
    setModalAbierto(false)
  }

  function revisarLinea(clave: string, aprobado: boolean) {
    setNumeroActa(null)
    setDetalles((actual) => actual.map((item) => (item.clave === clave ? { ...item, aprobado } : item)))
  }

  function eliminarLinea() {
    if (!lineaClave) {
      return
    }

    setNumeroActa(null)
    setDetalles((actual) => actual.filter((item) => item.clave !== lineaClave))
    setModalAbierto(false)
  }

  async function registrar() {
    const error = validarEncabezado(fechaInicial, fechaFinal, arquitectoId, revisorId, contratistaId)
    if (error) {
      await avisar(error)
      return
    }

    const confirmacion = await Swal.fire({
      icon: 'question',
      title: editando ? '¿Desea guardar los cambios del acta?' : '¿Desea registrar el acta?',
      showCancelButton: true,
      confirmButtonText: editando ? 'Guardar' : 'Registrar',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#1abb9c',
    })
    if (!confirmacion.isConfirmed) {
      return
    }

    setGuardando(true)
    const cuerpo = cuerpoActa()
    try {
      if (editando) {
        const { data } = await cliente.put<ActaGuardada>(`/api/actas/${numeroRuta}`, cuerpo)
        aplicarActa(data)
        consultas.setQueryData(['acta', numeroRuta], data)
        await consultas.invalidateQueries({ queryKey: ['actas'] })
        await Swal.fire({
          icon: 'success',
          title: '¡Finalizado!',
          text: `Acta N° ${data.numeroActa}`,
          confirmButtonColor: '#1abb9c',
        })
        if ((data.advertencias ?? []).length === 0) {
          navegar('/actas')
        }
        return
      }

      const { data } = await cliente.post<ActaCreada>('/api/actas', cuerpo)
      limpiarFormulario()
      setNumeroActa(data.numeroActa)
      descartarBorradorActa()
      await consultas.invalidateQueries({ queryKey: ['actas'] })
      await Swal.fire({
        icon: 'success',
        title: '¡Finalizado!',
        text: `Acta N° ${data.numeroActa}`,
        confirmButtonColor: '#1abb9c',
      })
      navegar((data.advertencias ?? []).length > 0 ? `/actas/${data.numeroActa}` : '/actas')
    } catch (error) {
      if (await marcarConflicto(error)) {
        return
      }

      const texto = mensajeError(error)
      if (esMensajeJustificacion(texto)) {
        const candidata = detalles.find((item) => (item.justificacionPrecio ?? '').trim().length < 10) ?? detalles[0]
        setErrorJustificacion(texto)
        if (candidata) {
          abrirLinea(candidata)
        }
        return
      }

      await avisar(texto)
    } finally {
      setGuardando(false)
    }
  }

  async function cancelar() {
    const confirmacion = await Swal.fire({
      icon: 'warning',
      title: '¿Desea cancelar el acta?',
      showCancelButton: true,
      confirmButtonText: 'Sí, cancelar',
      cancelButtonText: 'Volver',
      confirmButtonColor: '#d9534f',
    })
    if (!confirmacion.isConfirmed) {
      return
    }

    if (!editando) {
      limpiarFormulario()
      setNumeroActa(null)
      descartarBorradorActa()
    }

    navegar('/actas')
  }

  async function cambiarCierre(cerrar: boolean) {
    const confirmacion = await Swal.fire({
      icon: 'question',
      title: cerrar ? '¿Desea cerrar el acta?' : '¿Desea reabrir el acta?',
      text: cerrar
        ? 'Solo se cierra un acta revisada. Después nadie podrá modificar ítems.'
        : 'Volverá a Revisada. Para corregir ítems hay que devolverla a borrador.',
      showCancelButton: true,
      confirmButtonText: cerrar ? 'Cerrar' : 'Reabrir',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#1abb9c',
    })
    if (!confirmacion.isConfirmed) {
      return
    }

    await ejecutarTransicion(
      () => cliente.put<ActaGuardada>(`/api/actas/${numeroRuta}/cierre`, {
        cerrada: cerrar,
        rowVersion: version || null,
      }).then((respuesta) => respuesta.data),
      cerrar ? 'Acta cerrada' : 'Acta reabierta',
    )
  }

  async function enviarRevision() {
    const confirmacion = await Swal.fire({
      icon: 'question',
      title: '¿Enviar el acta a revisión?',
      text: 'Nadie podrá modificar ítems hasta que se devuelva a borrador.',
      showCancelButton: true,
      confirmButtonText: 'Enviar a revisión',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#1abb9c',
    })
    if (!confirmacion.isConfirmed) {
      return
    }

    await ejecutarTransicion(
      () => cliente.post<ActaGuardada>(`/api/actas/${numeroRuta}/enviar-revision`, {
        rowVersion: version || null,
      }).then((respuesta) => respuesta.data),
      'Acta en revisión',
    )
  }

  async function devolverActa() {
    const confirmacion = await Swal.fire({
      icon: 'question',
      title: '¿Devolver el acta a borrador?',
      input: 'textarea',
      inputLabel: 'Comentario',
      inputPlaceholder: 'Qué hay que corregir',
      inputAttributes: { maxlength: '500' },
      showCancelButton: true,
      confirmButtonText: 'Devolver',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#1abb9c',
      inputValidator: (valor) => {
        const texto = valor.trim()
        if (texto.length < 10) {
          return 'El comentario debe tener al menos 10 caracteres.'
        }
        if (texto.length > 500) {
          return 'El comentario no puede superar 500 caracteres.'
        }
        return undefined
      },
    })
    if (!confirmacion.isConfirmed || typeof confirmacion.value !== 'string') {
      return
    }

    const comentario = confirmacion.value.trim()
    await ejecutarTransicion(
      () => cliente.post<ActaGuardada>(`/api/actas/${numeroRuta}/devolver`, {
        comentario,
        rowVersion: version || null,
      }).then((respuesta) => respuesta.data),
      'Acta devuelta',
    )
  }

  async function terminarRevision() {
    if (detalles.some((item) => item.aprobado == null)) {
      return
    }

    const confirmacion = await Swal.fire({
      icon: 'question',
      title: '¿Terminar la revisión?',
      text: 'El acta quedará revisada. El administrador podrá cerrarla.',
      showCancelButton: true,
      confirmButtonText: 'Terminar revisión',
      cancelButtonText: 'Cancelar',
      confirmButtonColor: '#1abb9c',
    })
    if (!confirmacion.isConfirmed) {
      return
    }

    setGuardando(true)
    try {
      const guardada = await cliente.put<ActaGuardada>(`/api/actas/${numeroRuta}`, cuerpoActa())
      const { data } = await cliente.post<ActaGuardada>(`/api/actas/${numeroRuta}/terminar-revision`, {
        rowVersion: guardada.data.rowVersion,
      })
      publicarActa(data)
      await Swal.fire({
        icon: 'success',
        title: 'Revisión terminada',
        text: `Acta N° ${data.numeroActa}`,
        confirmButtonColor: '#1abb9c',
      })
    } catch (error) {
      if (await marcarConflicto(error)) {
        return
      }

      await avisar(mensajeError(error))
    } finally {
      setGuardando(false)
    }
  }

  function cuerpoActa() {
    return {
      fechaInicial,
      fechaFinal,
      arquitectoId,
      revisorId,
      contratistaId,
      observacion: observacion.trim() || null,
      rowVersion: version || null,
      detalles: detalles.map((item) => ({
        id: item.id,
        tipoUsuarioId: item.tipoUsuarioId,
        construccionId: item.construccionId,
        conceptoId: item.conceptoId,
        unidadMedidaId: item.unidadMedidaId,
        insumoId: item.insumoId,
        cantidad: item.cantidad,
        precio: item.precio,
        descripcion: item.descripcion,
        aprobado: item.aprobado,
        presupuestoItemId: item.presupuestoItemId,
        justificacionPrecio: item.justificacionPrecio,
        noPresupuestado: item.noPresupuestado,
        motivoNoPresupuestado: item.motivoNoPresupuestado,
      })),
    }
  }

  async function ejecutarTransicion(pedir: () => Promise<ActaGuardada>, titulo: string) {
    setGuardando(true)
    try {
      const data = await pedir()
      publicarActa(data)
      await Swal.fire({
        icon: 'success',
        title: titulo,
        text: `Acta N° ${data.numeroActa}`,
        confirmButtonColor: '#1abb9c',
      })
    } catch (error) {
      if (await marcarConflicto(error)) {
        return
      }

      await avisar(mensajeError(error))
    } finally {
      setGuardando(false)
    }
  }

  function publicarActa(data: ActaGuardada) {
    aplicarActa(data)
    consultas.setQueryData(['acta', numeroRuta], data)
    void consultas.invalidateQueries({ queryKey: ['actas'] })
  }

  async function marcarConflicto(error: unknown) {
    if (!axios.isAxiosError(error) || error.response?.status !== 409 || !editando) {
      return false
    }

    try {
      const { data } = await cliente.get<ActaGuardada>(`/api/actas/${numeroRuta}`)
      aplicarActa(data)
      consultas.setQueryData(['acta', numeroRuta], data)
    } catch (carga) {
      await avisar(mensajeError(carga))
    }

    setConflicto(true)
    return true
  }

  async function recargarActa() {
    try {
      const { data } = await cliente.get<ActaGuardada>(`/api/actas/${numeroRuta}`)
      aplicarActa(data)
      consultas.setQueryData(['acta', numeroRuta], data)
      setConflicto(false)
    } catch (error) {
      await avisar(mensajeError(error))
    }
  }

  function aplicarActa(acta: ActaGuardada) {
    setFechaInicial(acta.fechaInicial.slice(0, 10))
    setFechaFinal(acta.fechaFinal.slice(0, 10))
    setArquitectoId(acta.arquitectoId)
    setRevisorId(acta.revisorId)
    setContratistaId(acta.contratistaId)
    setObservacion(acta.observacion ?? '')
    setDetalles(acta.detalles.map(lineaDesdeServidor))
    setNumeroActa(acta.numeroActa)
    setEtapa(acta.etapa)
    setComentarioDevolucion(acta.comentarioDevolucion ?? null)
    setVersion(acta.rowVersion)
    setConflicto(false)
    setAdvertencias(acta.advertencias ?? [])
  }

  function limpiarFormulario() {
    setFechaInicial('')
    setFechaFinal('')
    setArquitectoId(0)
    setRevisorId(0)
    setContratistaId(0)
    setObservacion('')
    setDetalles([])
    setEtapa(etapaBorrador)
    setComentarioDevolucion(null)
    setVersion('')
    setConflicto(false)
    setAdvertencias([])
  }

  if (editando && !hidratada && actaConsulta.data) {
    aplicarActa(actaConsulta.data)
    setHidratada(true)
  }

  if (marcaNueva !== marcaAplicada) {
    setMarcaAplicada(marcaNueva)
    limpiarFormulario()
    setNumeroActa(null)
    setModalAbierto(false)
    setLineaClave(null)
    setLinea(lineaVacia())
    descartarBorradorActa()
  }

  return {
    errorCarga: editando && actaConsulta.isError ? actaConsulta.error : null,
    cargando: editando && !hidratada,
    editando,
    numeroRuta,
    conflicto,
    recargarActa,
    administrador,
    pestana,
    setPestana,
    fechaInicial,
    fechaFinal,
    arquitectoId,
    revisorId,
    contratistaId,
    revisor,
    arquitectos,
    revisores,
    contratistas,
    setFechaInicial,
    setFechaFinal,
    setArquitectoId,
    setRevisorId,
    setContratistaId,
    abrirNuevaLinea,
    detalles,
    advertencias,
    sesion,
    total,
    pendiente,
    todosRechazados,
    hayRechazo,
    revisarLinea,
    abrirLinea,
    observacion,
    setObservacion,
    guardando,
    acciones: accionesEtapa({
      tipoUsuario: sesion?.tipoUsuario,
      etapa,
      editando,
      pendientes: detalles.filter((item) => item.aprobado == null).length,
      comentarioDevolucion,
    }),
    enviarRevision,
    devolverActa,
    terminarRevision,
    registrar,
    cambiarCierre,
    cancelar,
    numeroActa,
    modalAbierto,
    lineaClave,
    linea,
    construcciones,
    conceptos,
    unidades,
    insumos,
    itemsPresupuesto,
    setModalAbierto,
    setLinea,
    guardarLinea,
    eliminarLinea,
    errorJustificacion,
    descartarErrorJustificacion: () => setErrorJustificacion(null),
  }
}
