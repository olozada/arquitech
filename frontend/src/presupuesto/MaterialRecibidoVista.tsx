import { OverlayTrigger, Table, Tooltip } from 'react-bootstrap'
import { dinero as formatoDinero } from '../actas/formato'
import { textoMaterialNoSuma, tituloColumnaMaterialRecibido, tituloRecibidoSinItem } from './materialRecibido'

function dinero(valor: number) {
  return formatoDinero(valor, 2)
}

export function EtiquetaMaterialRecibido() {
  return (
    <OverlayTrigger placement="top" overlay={<Tooltip id="material-recibido">{textoMaterialNoSuma}</Tooltip>}>
      <span title={textoMaterialNoSuma}>{tituloColumnaMaterialRecibido}</span>
    </OverlayTrigger>
  )
}

export function BloqueRecibidoSinItem({
  filas,
}: {
  filas: readonly { codigo: string; descripcion: string; materialRecibido: number; valorEjecutado: number }[]
}) {
  if (filas.length === 0) {
    return null
  }

  return (
    <section className="recibido-sin-item">
      <h2 className="h5 mt-4">{tituloRecibidoSinItem}</h2>
      <div className="catalogo-panel">
        <Table responsive size="sm" className="mb-0">
          <thead>
            <tr>
              <th>Ítem</th>
              <th className="text-end">Valor ejec.</th>
              <th className="text-end">
                <EtiquetaMaterialRecibido />
              </th>
            </tr>
          </thead>
          <tbody>
            {filas.map((fila) => (
              <tr key={`${fila.codigo}-${fila.descripcion}`}>
                <td>
                  {fila.codigo} {fila.descripcion}
                </td>
                <td className="text-end">{dinero(fila.valorEjecutado)}</td>
                <td className="text-end">{dinero(fila.materialRecibido)}</td>
              </tr>
            ))}
          </tbody>
        </Table>
      </div>
    </section>
  )
}
