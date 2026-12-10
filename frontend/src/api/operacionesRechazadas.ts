import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { cliente } from './cliente'
import type { components } from './esquema'
import type { FiltroRechazosMovil } from '../movil/rechazosMovil'
import { paramsOperacionesRechazadas } from '../movil/rechazosMovil'

export type OperacionRechazada = components['schemas']['OperacionRechazadaDto']
export type PaginaOperacionesRechazadas = components['schemas']['PaginaOperacionesRechazadasDto']

export function claveOperacionesRechazadas(filtro: FiltroRechazosMovil) {
  return ['operaciones-rechazadas-movil', filtro] as const
}

export function useOperacionesRechazadas(filtro: FiltroRechazosMovil) {
  return useQuery({
    queryKey: claveOperacionesRechazadas(filtro),
    queryFn: async () =>
      (await cliente.get<PaginaOperacionesRechazadas>('/api/movil/operaciones-rechazadas', {
        params: paramsOperacionesRechazadas(filtro),
      })).data,
  })
}

export function useAtenderOperacionRechazada() {
  const consultas = useQueryClient()
  return useMutation({
    mutationFn: async ({ id, nota }: { id: string; nota: string }) =>
      (
        await cliente.post<OperacionRechazada>(`/api/movil/operaciones-rechazadas/${id}/atender`, {
          nota,
        })
      ).data,
    onSuccess: () => {
      void consultas.invalidateQueries({ queryKey: ['operaciones-rechazadas-movil'] })
      void consultas.invalidateQueries({ queryKey: ['dashboard'] })
    },
  })
}