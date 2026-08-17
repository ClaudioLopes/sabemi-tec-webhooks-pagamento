import StatusBadge from './StatusBadge'

function formatarMoeda(valor) {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(valor)
}

function formatarData(isoString) {
  if (!isoString) return '—'
  return new Date(isoString).toLocaleString('pt-BR')
}

export default function PagamentosTable({ pagamentos, carregando, erro }) {
  if (erro) {
    return (
      <div className="alerta alerta--erro-geral">
        Não foi possível carregar os pagamentos: {erro}
      </div>
    )
  }

  if (carregando && pagamentos.length === 0) {
    return <div className="estado-vazio">Carregando pagamentos…</div>
  }

  if (pagamentos.length === 0) {
    return <div className="estado-vazio">Nenhum pagamento encontrado para os filtros atuais.</div>
  }

  return (
    <table className="tabela-pagamentos">
      <thead>
        <tr>
          <th>Recebido em</th>
          <th>ID transação</th>
          <th>ID contrato</th>
          <th>Valor</th>
          <th>Data pagamento</th>
          <th>Status banco</th>
          <th>Processamento</th>
        </tr>
      </thead>
      <tbody>
        {pagamentos.map((pagamento) => {
          const comErro = pagamento.statusProcessamento === 'Erro'
          return (
            <tr key={pagamento.id} className={comErro ? 'linha-com-erro' : ''}>
              <td>{formatarData(pagamento.recebidoEm)}</td>
              <td className="mono">{pagamento.idTransacao}</td>
              <td className="mono">{pagamento.idContrato}</td>
              <td>{formatarMoeda(pagamento.valor)}</td>
              <td>{formatarData(pagamento.dataPagamento)}</td>
              <td>{pagamento.statusBanco}</td>
              <td>
                <div className="celula-processamento">
                  <StatusBadge status={pagamento.statusProcessamento} />
                  {comErro && pagamento.mensagemErro && (
                    <span className="icone-alerta" title={pagamento.mensagemErro} role="img" aria-label="Erro">
                      ⚠️ {pagamento.mensagemErro}
                    </span>
                  )}
                </div>
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}
