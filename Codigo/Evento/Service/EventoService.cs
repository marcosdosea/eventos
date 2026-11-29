using Core;
using Core.Service;
using Core.DTO;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace Service
{
    public class EventoService : IEventoService
    {
        private const int PapelParticipante = 4;

        private readonly EventoContext _context;

        public EventoService(EventoContext context)
        {
            _context = context;
        }

        public Task<List<BipouEventoDTO>> GetEventosBipouAsync(string cpf, bool gestor, bool colaborador, CancellationToken cancellationToken = default)
        {
            var limpo = Util.Methods.RemoveNaoNumericos(cpf);
            if (limpo.Length != 11 || (!gestor && !colaborador))
                return Task.FromResult(new List<BipouEventoDTO>());
            var formatado = Util.Methods.PatternCpf(limpo);
            // A atribuição de gestor/colaborador pelo sistema grava S, apesar de já conceder acesso ao evento.
            // Somente vínculos ativos ou solicitados autorizam a consulta.
            return _context.Eventos.AsNoTracking()
                .Where(e => e.Status == "A" && e.Inscricaopessoaeventos.Any(i =>
                    (i.Status == "A" || i.Status == "S") &&
                    ((gestor && i.IdPapel == 2) || (colaborador && i.IdPapel == 3)) &&
                    (i.IdPessoaNavigation.Cpf == limpo || i.IdPessoaNavigation.Cpf == formatado)))
                .OrderBy(e => e.Id)
                .Select(e => new BipouEventoDTO(e.Id, e.Nome, e.DataInicio, e.DataFim))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Cria um novo evento
        /// </summary>
        /// <param name="evento"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        public uint Create(Evento evento, List<uint> idsAreaInteresse = null)
        {
            if (idsAreaInteresse != null && idsAreaInteresse.Any())
            {
                var areas = _context.Areainteresses.Where(a => idsAreaInteresse.Contains(a.Id)).ToList();
                foreach (var area in areas)
                {
                    evento.IdAreaInteresses.Add(area);
                }
            }
            
            _context.Add(evento);
            _context.SaveChanges();
            return (uint)evento.Id;
        }

        /// <summary>
        /// Deleta um evento do evento
        /// </summary>
        /// <param name="evento"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        public void Delete(uint Id)
        {
            var evento = _context.Eventos
                .Include(e => e.IdAreaInteresses)
                .Include(e => e.Inscricaopessoaeventos)
                    .ThenInclude(i => i.Pagamentos)
                .Include(e => e.Subeventos)
                    .ThenInclude(s => s.Inscricaopessoasubeventos)
                .Include(e => e.Subeventos)
                    .ThenInclude(s => s.Participacaopessoasubeventos)
                .Include(e => e.Subeventos)
                    .ThenInclude(s => s.IdTipoInscricaos)
                .Include(e => e.Modelocertificados)
                .Include(e => e.Modelocrachas)
                .Include(e => e.Participacaopessoaeventos)
                .Include(e => e.Tipoinscricaos)
                    .ThenInclude(t => t.IdSubEventos)
                .FirstOrDefault(e => e.Id == Id);

            if (evento == null)
            {
                return;
            }

            if (evento.Status == "A")
            {
                throw new ServiceException("Não é possível excluir um evento ativo. Cancele o evento antes de excluí-lo.");
            }

            if (evento.Inscricaopessoaeventos.Any(i => i.IdPapel == PapelParticipante) ||
                evento.Subeventos.Any(s => s.Inscricaopessoasubeventos.Any()))
            {
                throw new ServiceException("Não é possível excluir um evento que possui inscrições vinculadas.");
            }

            if (evento.Inscricaopessoaeventos.Any())
            {
                throw new ServiceException("Não é possível excluir um evento que possui vínculos de equipe, como gestores ou colaboradores.");
            }

            try
            {
                RemoverEventoComDependentes(evento);
            }
            catch (ServiceException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ServiceException("Não foi possível excluir o evento. Verifique se existem dependências ativas.", ex);
            }
        }

        /// <summary>
        /// Remove o evento e todas as linhas que dependem dele.
        /// As FKs do schema são ON DELETE RESTRICT, então as linhas dependentes
        /// precisam ser removidas antes dos pais (inscrição em subevento,
        /// participação em subevento, junção tipo-inscrição/subevento e pagamento).
        /// </summary>
        private void RemoverEventoComDependentes(Evento evento)
        {
            var idsSubeventos = evento.Subeventos.Select(s => s.Id).ToList();
            var idsInscricoes = evento.Inscricaopessoaeventos.Select(i => i.Id).ToList();
            var idsTiposInscricao = evento.Tipoinscricaos.Select(t => t.Id).ToList();

            if (idsSubeventos.Count > 0)
            {
                var inscricoesSub = _context.Inscricaopessoasubeventos
                    .Where(s => idsSubeventos.Contains(s.IdSubEvento))
                    .ToList();
                var participacoesSub = _context.Participacaopessoasubeventos
                    .Where(p => idsSubeventos.Contains(p.IdSubEvento))
                    .ToList();

                _context.Inscricaopessoasubeventos.RemoveRange(inscricoesSub);
                _context.Participacaopessoasubeventos.RemoveRange(participacoesSub);

                // Junção tipoinscricaosubevento (skip navigation): limpar a coleção
                // remove as linhas da tabela de junção.
                foreach (var subevento in evento.Subeventos)
                {
                    subevento.IdTipoInscricaos.Clear();
                }
            }

            if (idsInscricoes.Count > 0)
            {
                var pagamentos = _context.Pagamentos
                    .Where(p => idsInscricoes.Contains(p.IdInscricaoPessoaEvento))
                    .ToList();
                _context.Pagamentos.RemoveRange(pagamentos);
            }

            if (idsTiposInscricao.Count > 0)
            {
                // Inscrições que apontam para o tipo de inscrição deste evento
                // (FK RESTRICT) impedem a remoção do tipo.
                var inscricoesDoTipo = _context.Inscricaopessoaeventos
                    .Where(i => i.IdTipoInscricao.HasValue && idsTiposInscricao.Contains(i.IdTipoInscricao.Value))
                    .ToList();
                _context.Inscricaopessoaeventos.RemoveRange(inscricoesDoTipo);

                var inscricoesSubDoTipo = _context.Inscricaopessoasubeventos
                    .Where(s => s.IdTipoInscricao.HasValue && idsTiposInscricao.Contains(s.IdTipoInscricao.Value))
                    .ToList();
                _context.Inscricaopessoasubeventos.RemoveRange(inscricoesSubDoTipo);
            }

            if (evento.Tipoinscricaos != null)
            {
                foreach (var tipo in evento.Tipoinscricaos)
                {
                    tipo.IdSubEventos?.Clear();
                }
            }

            evento.IdAreaInteresses.Clear();

            _context.Subeventos.RemoveRange(evento.Subeventos);
            _context.Inscricaopessoaeventos.RemoveRange(evento.Inscricaopessoaeventos);
            _context.Modelocertificados.RemoveRange(evento.Modelocertificados);
            _context.Modelocrachas.RemoveRange(evento.Modelocrachas);
            _context.Participacaopessoaeventos.RemoveRange(evento.Participacaopessoaeventos);
            _context.Tipoinscricaos.RemoveRange(evento.Tipoinscricaos);

            _context.Eventos.Remove(evento);

            _context.SaveChanges();
        }

        /// <summary>
        /// Edita um evento
        /// </summary>
        /// <param name="evento"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        public bool Edit(Evento evento, List<uint> novosIdsAreaInteresse)
        {
            try
            {
                
                var local = _context.Eventos.Local.FirstOrDefault(e => e.Id == evento.Id);
                if (local != null)
                {
                    _context.Entry(local).State = EntityState.Detached;
                }

                var eventoExistente = _context.Eventos
                    .Include(e => e.IdAreaInteresses)
                    .FirstOrDefault(e => e.Id == evento.Id);

                if (eventoExistente == null) throw new ServiceException();

                bool vagasOfertadasAlteradas = eventoExistente.VagasOfertadas != evento.VagasOfertadas;

                var idsAtuaisNoBanco = eventoExistente.IdAreaInteresses.Select(ai => ai.Id).ToList();
                var idsDesejados = novosIdsAreaInteresse ?? new List<uint>();

                evento.FrequenciaMinimaCertificado = Math.Min(evento.FrequenciaMinimaCertificado, 100);
                evento.ValorInscricao = Math.Min(evento.ValorInscricao, 99999999);

                _context.Entry(eventoExistente).CurrentValues.SetValues(evento);

                if (evento.ImagemPortal != null && evento.ImagemPortal.Length > 0)
                {
                    eventoExistente.ImagemPortal = evento.ImagemPortal;
                }

                var paraRemover = eventoExistente.IdAreaInteresses
                    .Where(ai => !idsDesejados.Contains(ai.Id))
                    .ToList();

                foreach (var area in paraRemover)
                {
                    eventoExistente.IdAreaInteresses.Remove(area);
                }

                var idsParaAdicionar = idsDesejados
                    .Where(id => !idsAtuaisNoBanco.Contains(id))
                    .ToList();

                if (idsParaAdicionar.Any())
                {
                    var novasAreas = _context.Areainteresses
                        .Where(ai => idsParaAdicionar.Contains(ai.Id))
                        .ToList();

                    foreach (var area in novasAreas)
                    {
                        eventoExistente.IdAreaInteresses.Add(area);
                    }
                }
                

                if (vagasOfertadasAlteradas)
                {
                    AtualizarVagasDisponiveis(evento.Id, saveChanges: false);
                }

                if (evento.Status == "F")
                {
                    AtualizarFrequenciaFinal(evento.Id, saveChanges: false);
                    var subeventoService = new SubeventoService(_context);
                    foreach (var idSub in _context.Subeventos.Where(s => s.IdEvento == evento.Id).Select(s => s.Id).ToList())
                    {
                        subeventoService.AtualizarFrequenciaFinal(idSub, saveChanges: false);
                    }
                }
                _context.SaveChanges();
                return true;
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Erro ao atualizar o evento: {ex.Message}", ex);
                return false;
            }
        }

        /// <summary>
        /// Busca um evento
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        public Evento Get(uint id)
        {
            return _context.Eventos.FirstOrDefault(e => e.Id == id);
        }
        public EventoSimpleDTO GetEventoSimpleDto(uint id)
        {
            return _context.Eventos
                .AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => new EventoSimpleDTO
                {
                    Id = e.Id,
                    Nome = e.Nome,
                    Status = e.Status
                })
                .FirstOrDefault();
        }

        public IEnumerable<EventoSimpleDTO> GetAllSimpleDto()
        {
            return _context.Eventos
                .AsNoTracking()
                .OrderBy(e => e.Nome)
                .Select(e => new EventoSimpleDTO
                {
                    Id = e.Id,
                    Nome = e.Nome,
                    Status = e.Status
                })
                .ToList();
        }
    
        /// <summary>
        /// Busca todos os eventos
        /// </summary>
        /// <returns></returns>
        public IEnumerable<Evento> GetAll()
        {
            return _context.Eventos.AsNoTracking();
        }

        /// <summary>
        /// Retorna os eventos ativos, publicados e vigentes para a vitrine da Home sem trafegar o BLOB da capa.
        /// </summary>
        public IEnumerable<Evento> GetEventosVitrine(string? uf = null)
        {
            var now = DateTime.Now;
            var query = _context.Eventos
                .AsNoTracking()
                .Where(e => e.Status == "A" && e.EventoPublico == 1);

            if (!string.IsNullOrWhiteSpace(uf))
            {
                var ufLimpa = uf.Trim().ToUpper();
                query = query.Where(e => e.Estado != null && e.Estado.Trim().ToUpper() == ufLimpa);
            }

            query = query.Where(e =>
                e.DataFim.HasValue && e.DataFim.Value >= now &&
                e.DataInicioInscricao.HasValue &&
                (!e.DataFimInscricao.HasValue || e.DataFimInscricao.Value >= now)
            );

            var itens = query
                .OrderBy(e => e.DataInicio ?? e.DataInicioInscricao)
                .Select(e => new
                {
                    e.Id,
                    e.Nome,
                    e.Descricao,
                    e.DataInicio,
                    e.DataFim,
                    e.InscricaoGratuita,
                    e.Status,
                    e.DataInicioInscricao,
                    e.DataFimInscricao,
                    e.ValorInscricao,
                    e.EventoPublico,
                    e.Estado,
                    e.Cidade,
                    e.PossuiCertificado,
                    e.IdTipoEvento,
                    e.VagasOfertadas,
                    e.VagasReservadas,
                    e.VagasDisponiveis,
                    e.CargaHoraria,
                    PossuiImagem = e.ImagemPortal != null && e.ImagemPortal.Length > 0,
                    PossuiSubeventos = e.Subeventos.Any(),
                    TipoEvento = e.IdTipoEventoNavigation != null
                        ? new Tipoevento { Id = e.IdTipoEventoNavigation.Id, Nome = e.IdTipoEventoNavigation.Nome }
                        : null,
                    AreasInteresse = e.IdAreaInteresses
                        .Select(a => new Areainteresse { Id = a.Id, Nome = a.Nome })
                        .ToList()
                })
                .ToList();

            return itens.Select(x => new Evento
            {
                Id = x.Id,
                Nome = x.Nome,
                Descricao = x.Descricao,
                DataInicio = x.DataInicio,
                DataFim = x.DataFim,
                InscricaoGratuita = x.InscricaoGratuita,
                Status = x.Status,
                DataInicioInscricao = x.DataInicioInscricao,
                DataFimInscricao = x.DataFimInscricao,
                ValorInscricao = x.ValorInscricao,
                EventoPublico = x.EventoPublico,
                Estado = x.Estado,
                Cidade = x.Cidade,
                PossuiCertificado = x.PossuiCertificado,
                IdTipoEvento = x.IdTipoEvento,
                VagasOfertadas = x.VagasOfertadas,
                VagasReservadas = x.VagasReservadas,
                VagasDisponiveis = x.VagasDisponiveis,
                CargaHoraria = x.CargaHoraria,
                // Sinalizador de 1 byte evita trafegar o BLOB inteiro na vitrine mantendo o mapeamento PossuiImagemPortal.
                ImagemPortal = x.PossuiImagem ? new byte[] { 1 } : null,
                IdTipoEventoNavigation = x.TipoEvento,
                IdAreaInteresses = x.AreasInteresse,
                Subeventos = x.PossuiSubeventos ? new List<Subevento> { new Subevento { IdEvento = x.Id } } : new List<Subevento>()
            }).ToList();
        }

        public byte[]? GetImagemPortal(uint id)
        {
            return _context.Eventos
                .AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => e.ImagemPortal)
                .FirstOrDefault();
        }

        public IEnumerable<Evento> GetEventByCpf(string userCpf, uint idPapel)
        {
            var pessoa = _context.Pessoas.AsNoTracking().FirstOrDefault(p => p.Cpf == userCpf);
            if (pessoa == null)
            {
                throw new ServiceException("Pessoa não encontrada para o CPF fornecido.");
            }
            var eventos = from evento in _context.Eventos.AsNoTracking()
                join inscricao in _context.Inscricaopessoaeventos.AsNoTracking()
                    on evento.Id equals inscricao.IdEvento
                where inscricao.IdPessoa == pessoa.Id && inscricao.IdPapel == idPapel
                select evento;

            return eventos.ToList();
        }

        /// <summary>
        /// Obter eventos que iniciam com o nome
        /// </summary>
        /// <param name="nome">nome do evento</param>
        /// <returns>lista dos eventos</returns>
        public IEnumerable<EventoDTO> GetByNome(string Nome)
        {
            var query = from evento in _context.Eventos
                        where evento.Nome.StartsWith(Nome)
                        orderby evento.Nome
                        select new Core.DTO.EventoDTO
                        {
                            Id = evento.Id,
                            Nome = evento.Nome
                        };
            return query.AsNoTracking();
        }
        public string GetNomeById(uint id)
        {
            return _context.Eventos
                   .AsNoTracking()
                   .Where(t => t.Id == id)
                   .Select(t => t.Nome)
                   .FirstOrDefault();
        }
		public IEnumerable<Areainteresse> GetAreasInteresseByEventoId(uint eventoId)
		{
			var evento = _context.Eventos
								 .AsNoTracking()
								 .Include(e => e.IdAreaInteresses)
								 .FirstOrDefault(e => e.Id == eventoId);

			return evento?.IdAreaInteresses ?? Enumerable.Empty<Areainteresse>();
		}
		public void AtualizarVagasDisponiveis(uint idEvento, bool saveChanges = true)
        {
            var evento = _context.Eventos.FirstOrDefault(e => e.Id == idEvento);

            if (evento != null)
            {
                // As alterações pendentes substituem a versão persistida de cada inscrição.
                var alteradas = _context.ChangeTracker.Entries<Inscricaopessoaevento>()
                    .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                    .ToList();
                var idsAlterados = alteradas.Where(e => e.State != EntityState.Added)
                    .Select(e => e.Entity.Id).ToList();
                var quantidadeParticipantes = _context.Inscricaopessoaeventos
                    .Count(i => i.IdEvento == idEvento && i.IdPapel == PapelParticipante &&
                                i.Status != "C" && !idsAlterados.Contains(i.Id))
                    + alteradas.Count(e => e.State != EntityState.Deleted && e.Entity.IdEvento == idEvento &&
                                           e.Entity.IdPapel == PapelParticipante && e.Entity.Status != "C");

                evento.VagasDisponiveis = Math.Max(0, evento.VagasOfertadas - quantidadeParticipantes);

                if (saveChanges)
                {
                    _context.SaveChanges();
                }
            }
        }

        public void AtualizarFrequenciaFinal(uint idEvento, uint? idPessoa = null, bool saveChanges = true)
        {
            var evento = _context.Eventos.FirstOrDefault(e => e.Id == idEvento);
            if (evento == null)
                return;

            var inscricoes = _context.Inscricaopessoaeventos
                .Where(i => i.IdEvento == idEvento && i.IdPapel == PapelParticipante && i.Status != "C" && (!idPessoa.HasValue || i.IdPessoa == idPessoa.Value))
                .ToList();

            var rastreadas = _context.ChangeTracker.Entries<Participacaopessoaevento>().ToList();
            var idsRastreados = rastreadas
                .Where(e => e.State != EntityState.Added)
                .Select(e => e.Entity.Id)
                .ToHashSet();

            var presencasBanco = _context.Participacaopessoaeventos
                .AsNoTracking()
                .Where(p => p.IdEvento == idEvento && (!idPessoa.HasValue || p.IdPessoa == idPessoa.Value) && !idsRastreados.Contains(p.Id))
                .ToList();

            var presencasMemoria = rastreadas
                .Where(e => e.State != EntityState.Deleted && e.Entity.IdEvento == idEvento && (!idPessoa.HasValue || e.Entity.IdPessoa == idPessoa.Value))
                .Select(e => e.Entity);

            var presencasPorPessoa = presencasBanco
                .Concat(presencasMemoria)
                .GroupBy(p => p.IdPessoa)
                .ToDictionary(g => g.Key, g => g.Select(p => (p.Entrada, p.Saida)).ToList());

            foreach (var inscricao in inscricoes)
            {
                presencasPorPessoa.TryGetValue(inscricao.IdPessoa, out var periodos);
                inscricao.FrequenciaFinal = CalcularFrequencia(evento.DataInicio, evento.DataFim, evento.CargaHoraria, periodos ?? new());
            }

            if (saveChanges)
            {
                _context.SaveChanges();
            }
        }

        public static decimal CalcularFrequencia(
            DateTime? inicio, DateTime? fim, decimal cargaHoraria,
            IEnumerable<(DateTime Entrada, DateTime? Saida)> participacoes)
        {
            if (!inicio.HasValue || !fim.HasValue || fim <= inicio || cargaHoraria <= 0)
                return 0m;

            var periodos = participacoes
                .Where(p => p.Saida.HasValue && p.Saida.Value > p.Entrada)
                .Select(p => (
                    Inicio: p.Entrada < inicio.Value ? inicio.Value : p.Entrada,
                    Fim: p.Saida!.Value > fim.Value ? fim.Value : p.Saida.Value))
                .Where(p => p.Fim > p.Inicio)
                .OrderBy(p => p.Inicio)
                .ThenBy(p => p.Fim)
                .ToList();

            if (periodos.Count == 0) return 0m;

            long ticks = 0;
            var atual = periodos[0];
            foreach (var proximo in periodos.Skip(1))
            {
                if (proximo.Inicio <= atual.Fim)
                {
                    if (proximo.Fim > atual.Fim) atual.Fim = proximo.Fim;
                }
                else
                {
                    ticks += (atual.Fim - atual.Inicio).Ticks;
                    atual = proximo;
                }
            }
            ticks += (atual.Fim - atual.Inicio).Ticks;

            var percentual = (decimal)ticks * 100m / (cargaHoraria * (decimal)TimeSpan.TicksPerHour);
            return Math.Round(Math.Min(100m, percentual), 2, MidpointRounding.AwayFromZero);
        }

        public IEnumerable<Evento> Search(EventoFilterDTO filter, int pagina, int tamanhoPagina, out int totalRegistros)
        {
            var query = _context.Eventos
                .AsNoTracking()
                .Include(e => e.IdTipoEventoNavigation)
                .Include(e => e.IdAreaInteresses)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.TermoBusca))
            {
                var termos = filter.TermoBusca.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var termo in termos)
                {
                    var termoLike = $"%{termo}%";
                    query = query.Where(e => 
                        EF.Functions.Like(e.Nome, termoLike) || 
                        EF.Functions.Like(e.Descricao, termoLike) ||
                        (e.IdTipoEventoNavigation != null && EF.Functions.Like(e.IdTipoEventoNavigation.Nome, termoLike)) ||
                        e.IdAreaInteresses.Any(ai => EF.Functions.Like(ai.Nome, termoLike))
                    );
                }
            }

            if (filter.IdAreaInteresse.HasValue)
            {
                query = query.Where(e => e.IdAreaInteresses.Select(ai => ai.Id).Contains(filter.IdAreaInteresse.Value));
            }

            if (filter.IdTipoEvento.HasValue)
            {
                query = query.Where(e => e.IdTipoEvento == filter.IdTipoEvento.Value);
            }

            if (filter.Data.HasValue)
            {
                query = query.Where(e => e.DataInicio.HasValue && e.DataInicio.Value.Date >= filter.Data.Value.Date);
            }

            if (!string.IsNullOrWhiteSpace(filter.Estado))
            {
                var estadoLimpo = filter.Estado.Trim();
                query = query.Where(e => e.Estado != null && e.Estado.Trim() == estadoLimpo);
            }

            if (!string.IsNullOrWhiteSpace(filter.Cidade))
            {
                query = query.Where(e => e.Cidade == filter.Cidade);
            }

            if (filter.PossuiSubeventos.HasValue && filter.PossuiSubeventos.Value)
            {
                query = query.Where(e => e.Subeventos.Any());
            }

            if (filter.Gratuito.HasValue && filter.Gratuito.Value)
            {
                query = query.Where(e => e.InscricaoGratuita == 1 || e.ValorInscricao == 0);
            }

            if (filter.PossuiCertificado.HasValue && filter.PossuiCertificado.Value)
            {
                query = query.Where(e => e.PossuiCertificado == 1);
            }

            var now = DateTime.Now;
            query = query.Where(e => e.Status == "A" && e.EventoPublico == 1 && (!e.DataFimInscricao.HasValue || e.DataFimInscricao.Value >= now));

            totalRegistros = query.Count();
            tamanhoPagina = Math.Max(1, tamanhoPagina);
            long offset = (long)(Math.Max(1, pagina) - 1) * tamanhoPagina;
            if (offset >= totalRegistros)
                return Array.Empty<Evento>();

            var itens = query
                .OrderBy(e => e.DataInicio ?? e.DataInicioInscricao)
                .ThenBy(e => e.Id)
                .Skip((int)offset)
                .Take(tamanhoPagina)
                .Select(e => new
                {
                    e.Id,
                    e.Nome,
                    e.Descricao,
                    e.DataInicio,
                    e.DataFim,
                    e.InscricaoGratuita,
                    e.Status,
                    e.DataInicioInscricao,
                    e.DataFimInscricao,
                    e.ValorInscricao,
                    e.EventoPublico,
                    e.Estado,
                    e.Cidade,
                    e.PossuiCertificado,
                    e.IdTipoEvento,
                    e.VagasOfertadas,
                    e.VagasReservadas,
                    e.VagasDisponiveis,
                    e.CargaHoraria,
                    PossuiImagem = e.ImagemPortal != null && e.ImagemPortal.Length > 0,
                    PossuiSubeventos = e.Subeventos.Any(),
                    TipoEvento = e.IdTipoEventoNavigation != null
                        ? new Tipoevento { Id = e.IdTipoEventoNavigation.Id, Nome = e.IdTipoEventoNavigation.Nome }
                        : null,
                    AreasInteresse = e.IdAreaInteresses
                        .Select(a => new Areainteresse { Id = a.Id, Nome = a.Nome })
                        .ToList()
                })
                .ToList();

            return itens.Select(x => new Evento
            {
                Id = x.Id,
                Nome = x.Nome,
                Descricao = x.Descricao,
                DataInicio = x.DataInicio,
                DataFim = x.DataFim,
                InscricaoGratuita = x.InscricaoGratuita,
                Status = x.Status,
                DataInicioInscricao = x.DataInicioInscricao,
                DataFimInscricao = x.DataFimInscricao,
                ValorInscricao = x.ValorInscricao,
                EventoPublico = x.EventoPublico,
                Estado = x.Estado,
                Cidade = x.Cidade,
                PossuiCertificado = x.PossuiCertificado,
                IdTipoEvento = x.IdTipoEvento,
                VagasOfertadas = x.VagasOfertadas,
                VagasReservadas = x.VagasReservadas,
                VagasDisponiveis = x.VagasDisponiveis,
                CargaHoraria = x.CargaHoraria,
                ImagemPortal = x.PossuiImagem ? new byte[] { 1 } : null,
                IdTipoEventoNavigation = x.TipoEvento,
                IdAreaInteresses = x.AreasInteresse,
                Subeventos = x.PossuiSubeventos ? new List<Subevento> { new Subevento { IdEvento = x.Id } } : new List<Subevento>()
            }).ToList();
        }

        public uint VerificarPerfilAtual(IList<string> roles, String perfilAtivo, uint idPapel)
        {
            if (!string.IsNullOrEmpty(perfilAtivo))
            {

                if (perfilAtivo == "ADMINISTRADOR")
                {
                    idPapel = 1;
                }
                else if (perfilAtivo == "GESTOR")
                {
                    idPapel = 2;
                }
                else if (perfilAtivo == "COLABORADOR")
                {
                    idPapel = 3;


                }
            }
            else
            {
                if (roles.Contains("ADMINISTRADOR"))
                {
                    idPapel = 1;
                }
                else if (roles.Contains("GESTOR"))
                {
                    idPapel = 2;
                }
                else if (roles.Contains("COLABORADOR"))
                {
                    idPapel = 3;
                }   
            }
            
            return idPapel;
        }

        private IQueryable<Inscricaopessoaevento> QueryParticipantes(uint idEvento, DashboardFiltrosDTO filtros)
        {
            var query = _context.Inscricaopessoaeventos
                .AsNoTracking()
                .Where(i => i.IdEvento == idEvento && i.IdPapel == 4);

            if (filtros.IdTipoInscricao.HasValue)
                query = query.Where(i => i.IdTipoInscricao == filtros.IdTipoInscricao.Value);

            if (filtros.DataInicio.HasValue)
                query = query.Where(i => i.DataInscricao >= filtros.DataInicio.Value);

            if (filtros.DataFim.HasValue)
            {
                var fim = filtros.DataFim.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(i => i.DataInscricao <= fim);
            }

            if (filtros.IdSubevento.HasValue)
            {
                var idSub = filtros.IdSubevento.Value;
                var pessoasSub = _context.Inscricaopessoasubeventos
                    .AsNoTracking()
                    .Where(s => s.IdSubEvento == idSub && s.IdPapel == 4)
                    .Select(s => s.IdPessoa)
                    .Distinct();
                query = query.Where(i => pessoasSub.Contains(i.IdPessoa));
            }

            return query;
        }

        /// <summary>
        /// Aba 1 do Dashboard (Visão Geral &amp; Finanças) - Issue #727.
        /// Agrega inscrições de participantes (IdPapel=4) + pagamentos.
        /// Status inscrição: A=Ativa, S=Solicitada, C=Cancelada.
        /// Status pagamento: C=Confirmado, S=Solicitado. Forma: P/C/B/D.
        /// </summary>
        public DashboardFinanceiroDTO GetDashboardFinanceiro(uint idEvento, DashboardFiltrosDTO filtros)
        {
            filtros ??= new DashboardFiltrosDTO();
            var resultado = new DashboardFinanceiroDTO();

            var evento = _context.Eventos.AsNoTracking().FirstOrDefault(e => e.Id == idEvento);
            if (evento == null)
                throw new ServiceException("Evento não encontrado.");

            resultado.VagasOfertadas = evento.VagasOfertadas;

            var inscricoes = QueryParticipantes(idEvento, filtros).ToList();
            var total = inscricoes.Count;
            resultado.TotalInscritos = total;
            resultado.PercentualOcupacao = evento.VagasOfertadas > 0
                ? Math.Round((decimal)total * 100 / evento.VagasOfertadas, 2)
                : 0;

            // Funil A/C/S
            var ativas = inscricoes.Count(i => i.Status == "A");
            var solicitadas = inscricoes.Count(i => i.Status == "S");
            var canceladas = inscricoes.Count(i => i.Status == "C");
            resultado.Funil = new FunilInscricoesDTO
            {
                Ativas = ativas,
                AtivasPercentual = total > 0 ? Math.Round((decimal)ativas * 100 / total, 1) : 0,
                Solicitadas = solicitadas,
                SolicitadasPercentual = total > 0 ? Math.Round((decimal)solicitadas * 100 / total, 1) : 0,
                Canceladas = canceladas,
                CanceladasPercentual = total > 0 ? Math.Round((decimal)canceladas * 100 / total, 1) : 0
            };

            // Por categoria (TipoInscricao)
            var tipos = _context.Tipoinscricaos
                .AsNoTracking()
                .Where(t => t.IdEvento == idEvento)
                .ToDictionary(t => t.Id, t => t.Nome);
            resultado.PorCategoria = inscricoes
                .GroupBy(i => i.IdTipoInscricao)
                .Select(g => new CategoriaInscricaoDTO
                {
                    IdTipoInscricao = g.Key,
                    Nome = g.Key.HasValue && tipos.ContainsKey(g.Key.Value)
                        ? tipos[g.Key.Value]
                        : "Sem categoria",
                    Quantidade = g.Count(),
                    Percentual = total > 0 ? Math.Round((decimal)g.Count() * 100 / total, 1) : 0,
                    ValorTotal = g.Sum(x => x.ValorTotal)
                })
                .OrderByDescending(c => c.Quantidade)
                .ToList();

            // Pagamentos das inscrições filtradas
            var idsInscricoes = inscricoes.Select(i => i.Id).ToList();
            var pagamentos = idsInscricoes.Count == 0
                ? new List<Pagamento>()
                : _context.Pagamentos
                    .AsNoTracking()
                    .Where(p => idsInscricoes.Contains(p.IdInscricaoPessoaEvento))
                    .ToList();

            var confirmados = pagamentos.Where(p => p.Status == "C").ToList();
            var emAberto = pagamentos.Where(p => p.Status == "S").ToList();

            resultado.ReceitaConfirmada = confirmados.Sum(p => p.Valor);
            resultado.ValorEmAberto = emAberto.Sum(p => p.Valor);
            resultado.PagamentosEmAberto = emAberto.Count;
            resultado.TicketMedio = total > 0
                ? Math.Round(resultado.ReceitaConfirmada / total, 2)
                : 0;

            static string NomeForma(string forma) => forma switch
            {
                "P" => "PIX Instantâneo",
                "C" => "Cartão de Crédito",
                "B" => "Boleto Bancário",
                "D" => "Dinheiro",
                _ => forma
            };

            resultado.PorForma = confirmados
                .GroupBy(p => p.Forma)
                .Select(g => new FormaPagamentoDTO
                {
                    Forma = g.Key,
                    NomeExibicao = NomeForma(g.Key),
                    Quantidade = g.Count(),
                    ValorTotal = g.Sum(p => p.Valor),
                    Percentual = resultado.ReceitaConfirmada > 0
                        ? Math.Round(g.Sum(p => p.Valor) * 100 / resultado.ReceitaConfirmada, 1)
                        : 0
                })
                .OrderByDescending(f => f.ValorTotal)
                .ToList();

            return resultado;
        }

        /// <summary>
        /// Aba 2 do Dashboard (Operação &amp; Presença) - Issue #727.
        /// Presentes via Participacao (evento ou subevento filtrado),
        /// aptos via FrequenciaFinal &gt;= FrequenciaMinimaCertificado,
        /// demografia via Pessoa.Sexo/Estado.
        /// </summary>
        public DashboardOperacaoDTO GetDashboardOperacao(uint idEvento, DashboardFiltrosDTO filtros)
        {
            filtros ??= new DashboardFiltrosDTO();
            var resultado = new DashboardOperacaoDTO();

            var evento = _context.Eventos.AsNoTracking().FirstOrDefault(e => e.Id == idEvento);
            if (evento == null)
                throw new ServiceException("Evento não encontrado.");

            var inscricoes = QueryParticipantes(idEvento, filtros).ToList();
            var total = inscricoes.Count;
            var idsPessoas = inscricoes.Select(i => i.IdPessoa).Distinct().ToList();

            // Presentes: check-in registrado. Com filtro de subevento, usa participação do subevento.
            List<uint> presentesIds;
            if (filtros.IdSubevento.HasValue)
            {
                var idSub = filtros.IdSubevento.Value;
                presentesIds = _context.Participacaopessoasubeventos
                    .AsNoTracking()
                    .Where(p => p.IdSubEvento == idSub && idsPessoas.Contains(p.IdPessoa))
                    .Select(p => p.IdPessoa)
                    .Distinct()
                    .ToList();
            }
            else
            {
                presentesIds = _context.Participacaopessoaeventos
                    .AsNoTracking()
                    .Where(p => p.IdEvento == idEvento && idsPessoas.Contains(p.IdPessoa))
                    .Select(p => p.IdPessoa)
                    .Distinct()
                    .ToList();
            }
            resultado.Presentes = presentesIds.Count;
            resultado.Ausentes = Math.Max(0, total - resultado.Presentes);

            // Aptos a certificado + frequência média (base: inscrições ativas)
            var ativas = inscricoes.Where(i => i.Status == "A").ToList();
            var baseCert = ativas.Count > 0 ? ativas : inscricoes;
            if (filtros.IdSubevento.HasValue)
            {
                var idsBaseCert = baseCert.Select(i => i.IdPessoa).Distinct().ToList();
                var subevento = _context.Subeventos.AsNoTracking()
                    .FirstOrDefault(s => s.Id == filtros.IdSubevento.Value && s.IdEvento == idEvento);
                var frequenciasSub = _context.Inscricaopessoasubeventos.AsNoTracking()
                    .Where(s => s.IdSubEvento == filtros.IdSubevento.Value && s.IdPapel == 4 &&
                                s.Status != "C" && idsBaseCert.Contains(s.IdPessoa))
                    .ToList();
                var ativasSub = frequenciasSub.Where(s => s.Status == "A").ToList();
                var baseSub = ativasSub.Count > 0 ? ativasSub : frequenciasSub;
                resultado.AptosCertificado = subevento == null ? 0 :
                    baseSub.Count(s => s.FrequenciaFinal >= subevento.FrequenciaMinimaCertificado);
                resultado.FrequenciaMedia = baseSub.Count > 0
                    ? Math.Round(baseSub.Average(s => s.FrequenciaFinal), 2)
                    : 0;
            }
            else
            {
                resultado.AptosCertificado = baseCert.Count(i => i.FrequenciaFinal >= evento.FrequenciaMinimaCertificado);
                resultado.FrequenciaMedia = baseCert.Count > 0
                    ? Math.Round(baseCert.Average(i => i.FrequenciaFinal), 2)
                    : 0;
            }

            // Ocupação por subevento (exclui canceladas)
            var subeventos = _context.Subeventos
                .AsNoTracking()
                .Where(s => s.IdEvento == idEvento)
                .OrderBy(s => s.Nome)
                .ToList();
            if (filtros.IdSubevento.HasValue)
                subeventos = subeventos.Where(s => s.Id == filtros.IdSubevento.Value).ToList();

            var ocupacao = new List<OcupacaoSubeventoDTO>();
            foreach (var sub in subeventos)
            {
                var q = _context.Inscricaopessoasubeventos
                    .AsNoTracking()
                    .Where(s => s.IdSubEvento == sub.Id && s.IdPapel == 4 && s.Status != "C");
                if (filtros.IdTipoInscricao.HasValue)
                    q = q.Where(s => s.IdTipoInscricao == filtros.IdTipoInscricao.Value);
                if (filtros.DataInicio.HasValue)
                    q = q.Where(s => s.DataInscricao >= filtros.DataInicio.Value);
                if (filtros.DataFim.HasValue)
                {
                    var fim = filtros.DataFim.Value.Date.AddDays(1).AddTicks(-1);
                    q = q.Where(s => s.DataInscricao <= fim);
                }
                var ocupados = q.Select(s => s.IdPessoa).Distinct().Count();
                var vagas = (int)sub.VagasOfertadas;
                ocupacao.Add(new OcupacaoSubeventoDTO
                {
                    IdSubevento = sub.Id,
                    Nome = sub.Nome,
                    Ocupados = ocupados,
                    VagasOfertadas = vagas,
                    Percentual = vagas > 0 ? Math.Round((decimal)ocupados * 100 / vagas, 1) : 0
                });
            }
            resultado.OcupacaoSubeventos = ocupacao;

            // Demografia: sexo + origem (top 3 UFs + Outros)
            if (idsPessoas.Count == 0)
                return resultado;

            var pessoas = _context.Pessoas
                .AsNoTracking()
                .Where(p => idsPessoas.Contains(p.Id))
                .Select(p => new { p.Sexo, p.Estado })
                .ToList();

            var denominador = pessoas.Count;
            var fem = pessoas.Count(p => p.Sexo == "F");
            var masc = pessoas.Count(p => p.Sexo == "M");
            resultado.PorSexo = new DistribuicaoSexoDTO
            {
                Feminino = fem,
                FemininoPercentual = denominador > 0 ? Math.Round((decimal)fem * 100 / denominador, 1) : 0,
                Masculino = masc,
                MasculinoPercentual = denominador > 0 ? Math.Round((decimal)masc * 100 / denominador, 1) : 0,
                NaoInformado = Math.Max(0, denominador - fem - masc)
            };

            var porUf = pessoas
                .GroupBy(p => string.IsNullOrWhiteSpace(p.Estado) ? "NI" : p.Estado!.Trim().ToUpper())
                .Select(g => new { Estado = g.Key, Qtd = g.Count() })
                .OrderByDescending(g => g.Qtd)
                .ToList();
            var top = porUf.Take(3).ToList();
            var resto = porUf.Skip(3).Sum(g => g.Qtd);
            var origem = top.Select(g => new OrigemGeograficaDTO
            {
                Estado = g.Estado,
                Quantidade = g.Qtd,
                Percentual = denominador > 0 ? Math.Round((decimal)g.Qtd * 100 / denominador, 1) : 0
            }).ToList();
            if (resto > 0)
                origem.Add(new OrigemGeograficaDTO
                {
                    Estado = "Outros",
                    Quantidade = resto,
                    Percentual = denominador > 0 ? Math.Round((decimal)resto * 100 / denominador, 1) : 0
                });
            resultado.PorOrigem = origem;

            return resultado;
        }
    }
}
