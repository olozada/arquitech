export function exigeMotivoPrecio(precioLista: number | null, precioPactado: number, motivo: string) {
  if (precioLista != null && precioLista === precioPactado) {
    return true
  }

  return motivo.trim().length > 0
}

export function columnasRecepcion(verPrecios: boolean) {
  const columnas = ['Pedido', 'Ya recibido', 'Saldo', 'Conforme', 'Rechazado', 'Motivo']
  return verPrecios ? [...columnas, 'Precio pactado', 'Subtotal'] : columnas
}

export function textoCruce(resultado: string | null | undefined) {
  switch (resultado) {
    case 'Ok':
      return 'Coincide'
    case 'DiferenciaPrecio':
      return 'Diferencia de precio'
    case 'FacturadoSinRecibir':
      return 'Facturado sin recibir'
    case 'NoPedido':
      return 'No pedido'
    default:
      return ''
  }
}
