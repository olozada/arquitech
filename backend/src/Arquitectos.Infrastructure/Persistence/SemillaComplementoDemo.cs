using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using RegistroAuditoria = Arquitectos.Domain.Entidades.Auditoria;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.Persistence;

/// <summary>
/// Cubre las tablas que el generador de actas no toca y deja movimientos del mes indicado.
/// </summary>
public static class SemillaComplementoDemo
{
    public static async Task<string> AplicarAsync(
        ArquitectosDbContext contexto,
        DateOnly hoy,
        CancellationToken cancellationToken = default)
    {
        var inicioMes = new DateOnly(hoy.Year, hoy.Month, 1);
        var instante = hoy.ToDateTime(new TimeOnly(16, 0), DateTimeKind.Utc);
        var adminId = await contexto.Usuarios
            .OrderBy(usuario => usuario.Id)
            .Select(usuario => usuario.Id)
            .FirstAsync(cancellationToken);

        await AgregarUsuariosAsync(contexto, cancellationToken);
        await AgregarManoObraAsync(contexto, cancellationToken);
        await contexto.SaveChangesAsync(cancellationToken);

        var torre = await ObraAsync(contexto, "Edificio Torre Café – Armenia", cancellationToken);
        var colegio = await ObraAsync(contexto, "Colegio Rural Montenegro – Bloque B", cancellationToken);
        var portal = await ObraAsync(contexto, "Centro Comercial Portal del Quindío – Locales", cancellationToken);
        var ferreteria = await contexto.Proveedores.SingleAsync(proveedor => proveedor.Nombre == "Ferretería La Sexta", cancellationToken);
        var cemento = await contexto.Insumos.SingleAsync(insumo => insumo.Descripcion == "Cemento gris 50 kg", cancellationToken);
        var bloque = await contexto.Insumos.SingleAsync(insumo => insumo.Descripcion == "Bloque de arcilla #5", cancellationToken);
        var unidadM2 = await contexto.UnidadesMedida.SingleAsync(unidad => unidad.Nombre == "m2", cancellationToken);
        var conceptoMamposteria = await contexto.Conceptos.SingleAsync(concepto => concepto.Descripcion == "Mampostería bloque #5", cancellationToken);
        var almacenista = await contexto.Usuarios.SingleAsync(usuario => usuario.NombreUsuario == "almacenista.demo", cancellationToken);
        var cuadrilla = await contexto.Cuadrillas.SingleAsync(item => item.Nombre == "Cuadrilla de mampostería", cancellationToken);

        contexto.UsuarioConstrucciones.AddRange(
            new UsuarioConstruccion { UsuarioId = almacenista.Id, ConstruccionId = torre.Id },
            new UsuarioConstruccion { UsuarioId = almacenista.Id, ConstruccionId = portal.Id });

        var dispositivoId = Guid.Parse("11111111-1111-4111-8111-111111111111");
        contexto.Dispositivos.Add(new Dispositivo
        {
            Id = dispositivoId,
            UsuarioId = almacenista.Id,
            Nombre = "Almacén obra",
            Plataforma = "Android",
            VersionApp = "1.0.0",
            RegistradoEn = instante,
            UltimaSincronizacion = instante,
        });

        contexto.InsumoPreciosHistorial.Add(new InsumoPrecioHistorial
        {
            InsumoId = cemento.Id,
            PrecioBase = cemento.PrecioBase,
            PorcentajeIva = 19,
            Fecha = instante,
            UsuarioId = adminId,
        });

        var lista = new ListaPrecioProveedor
        {
            ProveedorId = ferreteria.Id,
            VigenteDesde = inicioMes,
            Archivo = "lista-ferreteria-mes.csv",
            UsuarioId = adminId,
            FechaRegistro = instante,
            ProductosNuevos = 0,
            PreciosCambiados = 1,
        };
        contexto.ListasPrecioProveedor.Add(lista);
        await contexto.SaveChangesAsync(cancellationToken);

        var precioCemento = await contexto.ProveedorMateriales
            .Where(precio => precio.ProveedorId == ferreteria.Id && precio.InsumoId == cemento.Id)
            .Select(precio => precio.Precio)
            .SingleAsync(cancellationToken);
        contexto.ProveedorMaterialHistorial.Add(new ProveedorMaterialHistorial
        {
            ProveedorId = ferreteria.Id,
            InsumoId = cemento.Id,
            PrecioAnterior = precioCemento,
            PrecioNuevo = precioCemento,
            ListaPrecioProveedorId = lista.Id,
            Fecha = instante,
        });

        var apu = new Apu
        {
            Codigo = "APU-MAMP-01",
            Descripcion = "Mampostería en bloque #5",
            UnidadMedidaId = unidadM2.Id,
            Unidad = "m2",
            ConceptoId = conceptoMamposteria.Id,
            Grupos =
            [
                new ApuGrupo
                {
                    Grupo = GrupoApu.Material,
                    Orden = 1,
                    Lineas =
                    [
                        new ApuLinea
                        {
                            Orden = 1,
                            InsumoId = bloque.Id,
                            Descripcion = bloque.Descripcion,
                            Unidad = "und",
                            Cantidad = 12.5m,
                            Modo = ModoLineaApu.Desperdicio,
                            Factor = 0.05m,
                        },
                        new ApuLinea
                        {
                            Orden = 2,
                            InsumoId = cemento.Id,
                            Descripcion = cemento.Descripcion,
                            Unidad = "und",
                            Cantidad = 0.4m,
                            Modo = ModoLineaApu.Desperdicio,
                            Factor = 0.05m,
                        },
                    ],
                },
                new ApuGrupo
                {
                    Grupo = GrupoApu.ManoObra,
                    Orden = 2,
                    Lineas =
                    [
                        new ApuLinea
                        {
                            Orden = 1,
                            CuadrillaId = cuadrilla.Id,
                            Descripcion = cuadrilla.Nombre,
                            Unidad = "día",
                            Cantidad = 0.35m,
                            Modo = ModoLineaApu.Rendimiento,
                            Factor = 1,
                        },
                    ],
                },
            ],
        };
        contexto.Apus.Add(apu);

        var presupuesto = new Presupuesto
        {
            ConstruccionId = torre.Id,
            Nombre = "Presupuesto Torre Café",
            Version = 1,
            Estado = EstadoPresupuesto.Aprobado,
            Fecha = inicioMes,
            FechaAprobacion = instante,
            UsuarioAprobacionId = adminId,
            MesesProyecto = 14,
            AreaConstruidaM2 = 2400,
            PctImprevistos = 0.05m,
            PctIncremento = 0.07m,
            PctAdministracion = 0.12m,
            PctUtilidad = 0.08m,
            PctIvaUtilidad = 0.19m,
            Capitulos =
            [
                new PresupuestoCapitulo
                {
                    Numero = 1,
                    Nombre = "Mampostería",
                    Orden = 1,
                    Items =
                    [
                        new PresupuestoItem
                        {
                            Codigo = "MAMP-01",
                            Descripcion = "Muro en bloque #5",
                            UnidadMedidaId = unidadM2.Id,
                            Unidad = "m2",
                            ConceptoId = conceptoMamposteria.Id,
                            Cantidad = 860,
                            ValorMaterialUnitario = 32_000,
                            ValorManoObraUnitario = 20_000,
                            Orden = 1,
                            Mediciones =
                            [
                                new PresupuestoMedicion
                                {
                                    Ubicacion = "Piso 1 a 4",
                                    Veces = 4,
                                    Largo = 40,
                                    Alto = 5.375m,
                                    Parcial = 860,
                                },
                            ],
                        },
                    ],
                },
            ],
        };
        contexto.Presupuestos.Add(presupuesto);
        contexto.Presupuestos.Add(new Presupuesto
        {
            ConstruccionId = colegio.Id,
            Nombre = "Presupuesto Colegio Bloque B",
            Version = 1,
            Estado = EstadoPresupuesto.Borrador,
            Fecha = inicioMes,
            MesesProyecto = 8,
            AreaConstruidaM2 = 980,
            Capitulos =
            [
                new PresupuestoCapitulo
                {
                    Numero = 1,
                    Nombre = "Acabados",
                    Orden = 1,
                    Items =
                    [
                        new PresupuestoItem
                        {
                            Codigo = "ACAB-01",
                            Descripcion = "Estuco y pintura",
                            Unidad = "m2",
                            Cantidad = 1200,
                            ValorMaterialUnitario = 8_000,
                            ValorManoObraUnitario = 11_500,
                            Orden = 1,
                        },
                    ],
                },
            ],
        });

        var ordenEmitida = Orden(1001, ferreteria.Id, torre.Id, inicioMes, hoy, EstadoOrdenCompra.Emitida, adminId, instante, "Entrega en patio de materiales.");
        var detalleEmitido = Detalle(torre.Id, cemento, 80, precioCemento);
        ordenEmitida.Detalles.Add(detalleEmitido);

        var ordenRecibida = Orden(1002, ferreteria.Id, portal.Id, inicioMes, hoy, EstadoOrdenCompra.Recibida, adminId, instante, "Recibida completa en el mes.");
        var detalleRecibido = Detalle(portal.Id, bloque, 500, 1_900);
        ordenRecibida.Detalles.Add(detalleRecibido);

        var ordenParcial = Orden(1003, ferreteria.Id, colegio.Id, inicioMes, hoy, EstadoOrdenCompra.RecibidaParcial, adminId, instante, "Faltante por daño en transporte.");
        var detalleParcial = Detalle(colegio.Id, cemento, 40, precioCemento);
        ordenParcial.Detalles.Add(detalleParcial);

        contexto.OrdenesCompra.AddRange(ordenEmitida, ordenRecibida, ordenParcial);
        await contexto.SaveChangesAsync(cancellationToken);

        contexto.Recepciones.Add(new Recepcion
        {
            OrdenCompraId = ordenRecibida.Id,
            TipoSoporte = TipoSoporteRecepcion.Remision,
            NumeroSoporte = "REM-1002",
            FechaSoporte = hoy,
            UsuarioId = almacenista.Id,
            FechaRegistro = instante,
            IdCliente = Guid.Parse("22222222-2222-4222-8222-222222222222"),
            Detalles =
            [
                new RecepcionDetalle
                {
                    OrdenCompraDetalleId = detalleRecibido.Id,
                    InsumoId = bloque.Id,
                    CantidadConforme = 500,
                    CantidadRechazada = 0,
                    MotivoRechazo = MotivoRechazoRecepcion.Ninguno,
                },
            ],
        });
        contexto.Recepciones.Add(new Recepcion
        {
            OrdenCompraId = ordenParcial.Id,
            TipoSoporte = TipoSoporteRecepcion.Remision,
            NumeroSoporte = "REM-1003",
            FechaSoporte = hoy,
            Observacion = "Llegan 30; se rechazan 4 por daño.",
            UsuarioId = almacenista.Id,
            FechaRegistro = instante,
            IdCliente = Guid.Parse("33333333-3333-4333-8333-333333333333"),
            Detalles =
            [
                new RecepcionDetalle
                {
                    OrdenCompraDetalleId = detalleParcial.Id,
                    InsumoId = cemento.Id,
                    CantidadConforme = 26,
                    CantidadRechazada = 4,
                    MotivoRechazo = MotivoRechazoRecepcion.Dano,
                    Observacion = "Sacos rotos.",
                },
            ],
        });

        var subtotal = decimal.Round(500 * 1_900m, 2);
        var factura = new Factura
        {
            Numero = "FE-1002",
            Fecha = hoy,
            ProveedorId = ferreteria.Id,
            OrdenCompra = ordenRecibida.Numero.ToString(),
            Origen = OrigenFactura.Manual,
            Subtotal = subtotal,
            Iva = decimal.Round(subtotal * 0.19m, 2),
            Total = decimal.Round(subtotal * 1.19m, 2),
            Estado = EstadoConciliacionFactura.Conciliada,
            ToleranciaAplicada = 0,
            FechaRegistro = instante,
            UsuarioRegistroId = adminId,
            Detalles =
            [
                new FacturaDetalle
                {
                    ConstruccionId = portal.Id,
                    InsumoId = bloque.Id,
                    Cantidad = 500,
                    Precio = 1_900,
                    Descripcion = bloque.Descripcion,
                    OrdenCompraDetalleId = detalleRecibido.Id,
                    ResultadoCruce = ResultadoCruceLinea.Ok,
                    DiferenciaPrecio = 0,
                    DiferenciaCantidad = 0,
                },
            ],
            OrdenesCompra =
            [
                new FacturaOrdenCompra { OrdenCompraId = ordenRecibida.Id },
            ],
        };
        contexto.Facturas.Add(factura);

        contexto.CotizacionesPricing.Add(new CotizacionPricing
        {
            Numero = 1,
            Nombre = "Cemento gris en Armenia",
            CreadaEn = instante,
            UsuarioId = adminId,
            Detalles =
            [
                new CotizacionPricingDetalle
                {
                    Ean = "7701234567890",
                    Nombre = cemento.Descripcion,
                    Marca = "Cemex",
                    Ciudad = "Armenia",
                    Precio = precioCemento,
                    Cantidad = 80,
                    Subtotal = decimal.Round(precioCemento * 80, 2),
                    FechaDato = hoy,
                },
            ],
        });

        var numeroActa = await contexto.Actas
            .OrderByDescending(acta => acta.FechaFinal)
            .ThenByDescending(acta => acta.NumeroActa)
            .Select(acta => acta.NumeroActa)
            .FirstAsync(cancellationToken);
        contexto.OperacionesMovil.Add(new OperacionMovil
        {
            IdOperacion = Guid.Parse("44444444-4444-4444-8444-444444444444"),
            DispositivoId = dispositivoId,
            UsuarioId = almacenista.Id,
            Tipo = "acta",
            NumeroActa = numeroActa,
            Estado = "aplicada",
            RecibidaEn = instante,
            CreadaEnDispositivo = instante,
        });
        contexto.Auditorias.Add(new RegistroAuditoria
        {
            Fecha = instante,
            UsuarioId = adminId,
            Entidad = "OrdenCompra",
            EntidadId = ordenEmitida.Id.ToString(),
            Accion = AccionAuditoria.Crear,
            Origen = "web",
            CambiosJson = "{\"estado\":\"Emitida\"}",
        });

        await contexto.SaveChangesAsync(cancellationToken);
        return $"Mes {inicioMes:yyyy-MM}: compras, facturas, presupuestos, APU y mano de obra.";
    }

    private static async Task AgregarUsuariosAsync(ArquitectosDbContext contexto, CancellationToken cancellationToken)
    {
        var arquitectoId = await contexto.Arquitectos
            .Where(persona => persona.Nombre == "Laura Restrepo Gómez")
            .Select(persona => persona.Id)
            .SingleAsync(cancellationToken);
        var contratistaId = await contexto.Contratistas
            .Where(persona => persona.Nombre == "Construcciones Quindío S.A.S.")
            .Select(persona => persona.Id)
            .SingleAsync(cancellationToken);
        var revisorId = await contexto.Revisores
            .Where(persona => persona.Nombre == "Ing. Carlos Arango")
            .Select(persona => persona.Id)
            .SingleAsync(cancellationToken);

        contexto.Usuarios.AddRange(
            Usuario("arquitecto.demo", "Laura Restrepo Gómez", PerfilesUsuario.Arquitecto, arquitectoId, null, null),
            Usuario("contratista.demo", "Construcciones Quindío S.A.S.", PerfilesUsuario.Contratista, null, contratistaId, null),
            Usuario("revisor.demo", "Ing. Carlos Arango", PerfilesUsuario.Revisor, null, null, revisorId),
            Usuario("almacenista.demo", "Almacenista de obra", PerfilesUsuario.Almacenista, null, null, null));
    }

    private static Usuario Usuario(
        string nombreUsuario,
        string nombre,
        int tipo,
        int? arquitectoId,
        int? contratistaId,
        int? revisorId) =>
        new()
        {
            NombreUsuario = nombreUsuario,
            Nombre = nombre,
            PasswordHash = SemillaInicial.AdminPasswordHash,
            TipoUsuarioId = tipo,
            ArquitectoId = arquitectoId,
            ContratistaId = contratistaId,
            RevisorId = revisorId,
            Activo = true,
            DebeCambiarContrasena = false,
        };

    private static async Task AgregarManoObraAsync(ArquitectosDbContext contexto, CancellationToken cancellationToken)
    {
        if (!await contexto.ParametrosManoObra.AnyAsync(cancellationToken))
        {
            contexto.ParametrosManoObra.Add(new ParametrosManoObra
            {
                DiasMes = 30,
                IncluirDiasNoHabiles = false,
                DiasHabilesAnio = 296,
            });
        }

        contexto.PrestacionesSociales.AddRange(
            new PrestacionSocial { Concepto = "Salud", Porcentaje = 8.5m, Orden = 1 },
            new PrestacionSocial { Concepto = "Pensión", Porcentaje = 12m, Orden = 2 },
            new PrestacionSocial { Concepto = "ARL", Porcentaje = 0.522m, Orden = 3 },
            new PrestacionSocial { Concepto = "Caja de compensación", Porcentaje = 4m, Orden = 4 },
            new PrestacionSocial { Concepto = "Prima", Porcentaje = 8.33m, Orden = 5 },
            new PrestacionSocial { Concepto = "Cesantías", Porcentaje = 8.33m, Orden = 6 },
            new PrestacionSocial { Concepto = "Intereses de cesantías", Porcentaje = 1m, Orden = 7 },
            new PrestacionSocial { Concepto = "Vacaciones", Porcentaje = 4.17m, Orden = 8 });

        var oficial = new Cargo { Nombre = "Oficial", SalarioMensual = 2_000_000 };
        var ayudante = new Cargo { Nombre = "Ayudante", SalarioMensual = 1_500_000 };
        var maestro = new Cargo { Nombre = "Maestro de obra", SalarioMensual = 3_200_000 };
        contexto.Cargos.AddRange(oficial, ayudante, maestro);
        contexto.Cuadrillas.Add(new Cuadrilla
        {
            Nombre = "Cuadrilla de mampostería",
            Descripcion = "Un oficial y un ayudante.",
            Integrantes =
            [
                new CuadrillaCargo { Cargo = oficial, Cantidad = 1 },
                new CuadrillaCargo { Cargo = ayudante, Cantidad = 1 },
            ],
        });
    }

    private static async Task<Construccion> ObraAsync(ArquitectosDbContext contexto, string nombre, CancellationToken cancellationToken) =>
        await contexto.Construcciones.SingleAsync(obra => obra.Descripcion == nombre, cancellationToken);

    private static OrdenCompra Orden(
        int numero,
        int proveedorId,
        int construccionId,
        DateOnly inicioMes,
        DateOnly hoy,
        EstadoOrdenCompra estado,
        int usuarioId,
        DateTime instante,
        string observacion) =>
        new()
        {
            Numero = numero,
            ProveedorId = proveedorId,
            ConstruccionId = construccionId,
            Fecha = inicioMes,
            FechaEntrega = hoy,
            LugarEntrega = "Obra",
            Observacion = observacion,
            Estado = estado,
            EmitidaEn = instante,
            EmitidaPorId = usuarioId,
            FechaRegistro = instante,
            UsuarioRegistroId = usuarioId,
        };

    private static OrdenCompraDetalle Detalle(int construccionId, Insumo insumo, decimal cantidad, decimal precio) =>
        new()
        {
            ConstruccionId = construccionId,
            InsumoId = insumo.Id,
            Cantidad = cantidad,
            PrecioPactado = precio,
            PrecioLista = precio,
            Descripcion = insumo.Descripcion,
            Subtotal = decimal.Round(cantidad * precio, 2),
        };
}
