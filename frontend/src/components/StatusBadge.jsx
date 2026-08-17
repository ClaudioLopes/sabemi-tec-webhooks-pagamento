const ESTILOS = {
  Sucesso: { classe: 'badge badge--sucesso', texto: 'Sucesso' },
  Erro: { classe: 'badge badge--erro', texto: 'Erro' },
  Pendente: { classe: 'badge badge--pendente', texto: 'Pendente' },
}

export default function StatusBadge({ status }) {
  const estilo = ESTILOS[status] || { classe: 'badge', texto: status }
  return <span className={estilo.classe}>{estilo.texto}</span>
}
