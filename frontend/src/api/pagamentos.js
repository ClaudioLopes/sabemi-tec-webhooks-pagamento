const API_URL = import.meta.env.VITE_API_URL || 'http://localhost:5080'

/**
 * Busca a lista de pagamentos recebidos, com filtros opcionais por status de
 * processamento (Pendente | Sucesso | Erro) e por id do contrato.
 */
export async function fetchPagamentos({ status, idContrato } = {}) {
  const params = new URLSearchParams()
  if (status) params.set('status', status)
  if (idContrato) params.set('idContrato', idContrato)
  params.set('tamanhoPagina', '100')

  const resposta = await fetch(`${API_URL}/api/pagamentos?${params.toString()}`)

  if (!resposta.ok) {
    const corpo = await resposta.json().catch(() => null)
    throw new Error(corpo?.erro || `Falha ao buscar pagamentos (HTTP ${resposta.status})`)
  }

  return resposta.json()
}
