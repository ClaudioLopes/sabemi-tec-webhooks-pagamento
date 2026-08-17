import { useCallback, useEffect, useState } from 'react'
import { fetchPagamentos } from './api/pagamentos'
import FiltrosBar from './components/FiltrosBar'
import PagamentosTable from './components/PagamentosTable'
import './App.css'

const INTERVALO_ATUALIZACAO_MS = 5000

function App() {
  const [pagamentos, setPagamentos] = useState([])
  const [carregando, setCarregando] = useState(true)
  const [erro, setErro] = useState(null)
  const [statusFiltro, setStatusFiltro] = useState('')
  const [idContratoFiltro, setIdContratoFiltro] = useState('')
  const [atualizacaoAutomatica, setAtualizacaoAutomatica] = useState(true)
  const [ultimaAtualizacao, setUltimaAtualizacao] = useState(null)

  const carregarPagamentos = useCallback(async () => {
    setCarregando(true)
    try {
      const dados = await fetchPagamentos({ status: statusFiltro, idContrato: idContratoFiltro })
      setPagamentos(dados.itens)
      setErro(null)
      setUltimaAtualizacao(new Date())
    } catch (err) {
      setErro(err.message)
    } finally {
      setCarregando(false)
    }
  }, [statusFiltro, idContratoFiltro])

  useEffect(() => {
    carregarPagamentos()
  }, [carregarPagamentos])

  useEffect(() => {
    if (!atualizacaoAutomatica) return undefined

    const id = setInterval(carregarPagamentos, INTERVALO_ATUALIZACAO_MS)
    return () => clearInterval(id)
  }, [atualizacaoAutomatica, carregarPagamentos])

  const totalErros = pagamentos.filter((p) => p.statusProcessamento === 'Erro').length

  return (
    <div className="pagina">
      <header className="cabecalho">
        <h1>Painel de Pagamentos — Sabemi</h1>
        <p className="subtitulo">
          Notificações de liquidação recebidas do banco parceiro via webhook.
        </p>
      </header>

      {totalErros > 0 && (
        <div className="alerta alerta--resumo">
          ⚠️ {totalErros} evento{totalErros > 1 ? 's' : ''} com falha de validação na página atual.
        </div>
      )}

      <FiltrosBar
        statusFiltro={statusFiltro}
        onStatusFiltroChange={setStatusFiltro}
        idContratoFiltro={idContratoFiltro}
        onIdContratoFiltroChange={setIdContratoFiltro}
        onAtualizar={carregarPagamentos}
        atualizando={carregando}
        atualizacaoAutomatica={atualizacaoAutomatica}
        onToggleAtualizacaoAutomatica={setAtualizacaoAutomatica}
      />

      <div className="rodape-info">
        {ultimaAtualizacao && <span>Última atualização: {ultimaAtualizacao.toLocaleTimeString('pt-BR')}</span>}
      </div>

      <PagamentosTable pagamentos={pagamentos} carregando={carregando} erro={erro} />
    </div>
  )
}

export default App
