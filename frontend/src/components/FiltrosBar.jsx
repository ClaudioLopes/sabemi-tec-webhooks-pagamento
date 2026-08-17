export default function FiltrosBar({
  statusFiltro,
  onStatusFiltroChange,
  idContratoFiltro,
  onIdContratoFiltroChange,
  onAtualizar,
  atualizando,
  atualizacaoAutomatica,
  onToggleAtualizacaoAutomatica,
}) {
  return (
    <div className="filtros-bar">
      <div className="filtro">
        <label htmlFor="filtro-status">Status</label>
        <select
          id="filtro-status"
          value={statusFiltro}
          onChange={(e) => onStatusFiltroChange(e.target.value)}
        >
          <option value="">Todos</option>
          <option value="Sucesso">Sucesso</option>
          <option value="Erro">Erro</option>
          <option value="Pendente">Pendente</option>
        </select>
      </div>

      <div className="filtro">
        <label htmlFor="filtro-contrato">ID do contrato</label>
        <input
          id="filtro-contrato"
          type="text"
          placeholder="ex: CT-1024"
          value={idContratoFiltro}
          onChange={(e) => onIdContratoFiltroChange(e.target.value)}
        />
      </div>

      <label className="filtro filtro--checkbox">
        <input
          type="checkbox"
          checked={atualizacaoAutomatica}
          onChange={(e) => onToggleAtualizacaoAutomatica(e.target.checked)}
        />
        Atualizar automaticamente (5s)
      </label>

      <button type="button" className="botao-atualizar" onClick={onAtualizar} disabled={atualizando}>
        {atualizando ? 'Atualizando…' : 'Atualizar agora'}
      </button>
    </div>
  )
}
