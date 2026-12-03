using Core.DTO;

namespace Core.Service
{
    public interface IEventoService
    {
        Task<List<BipouEventoDTO>> GetEventosBipouAsync(string cpf, bool gestor, bool colaborador, CancellationToken cancellationToken = default);
        uint Create(Evento evento, List<uint> idsAreaInteresse = null);
        bool Edit(Evento evento, List<uint> idsAreaInteresse);
        void Delete(uint Id);

        Evento Get(uint Id);

        EventoSimpleDTO GetEventoSimpleDto(uint id);

        IEnumerable<EventoSimpleDTO> GetAllSimpleDto();

        IEnumerable<Evento> GetAll();

        IEnumerable<Evento> GetEventosVitrine(string? uf = null);

        byte[]? GetImagemPortal(uint id);
        
        IEnumerable<Evento> GetEventByCpf(string userCpf, uint idPapel);

        IEnumerable<EventoDTO> GetByNome(string Nome);

		public IEnumerable<Areainteresse> GetAreasInteresseByEventoId(uint Id);

		string GetNomeById(uint id);

        void AtualizarVagasDisponiveis(uint idEvento, bool saveChanges = true);

        void AtualizarFrequenciaFinal(uint idEvento, uint? idPessoa = null, bool saveChanges = true);

        IEnumerable<Evento> Search(EventoFilterDTO filter, int pagina, int tamanhoPagina, out int totalRegistros);
        
        public uint VerificarPerfilAtual(IList<string> roles, String perfilAtivo, uint idPapel);

        DashboardFinanceiroDTO GetDashboardFinanceiro(uint idEvento, DashboardFiltrosDTO filtros);

        DashboardOperacaoDTO GetDashboardOperacao(uint idEvento, DashboardFiltrosDTO filtros);
    }
}
