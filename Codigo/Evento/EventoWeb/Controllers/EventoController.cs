using AutoMapper;
using Core;
using Core.DTO;
using Core.Service;
using EventoWeb.Helpers;
using EventoWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Diagnostics;
using System.Security.Claims;

namespace EventoWeb.Controllers
{
    [Route("[controller]")]
    [Authorize]
    public class EventoController : Controller
    {
        private readonly IEstadosbrasilService _estadosbrasilService;
        private readonly ITipoeventoService _tipoEventoService;
        private readonly IEventoService _eventoService;
        private readonly IPessoaService _pessoaService;
        private readonly IInscricaoService _inscricaoService;
        private readonly IAreaInteresseService _areaInteresseService;
        private readonly ISubeventoService _subeventoService;
        private readonly ITipoInscricaoService? _tipoInscricaoService;
        private readonly IWebHostEnvironment? _webHostEnvironment;
        private readonly IMapper _mapper;
        private readonly UserManager<UsuarioIdentity> _userManager;

        public EventoController(UserManager<UsuarioIdentity> userManager, IEventoService eventoService, IMapper mapper, IEstadosbrasilService estadosbrasilService, IInscricaoService inscricaoService, ITipoeventoService tipoeventoService, IAreaInteresseService areaInteresseService, IPessoaService pessoaService, ISubeventoService subeventoService, ITipoInscricaoService? tipoInscricaoService = null, IWebHostEnvironment? webHostEnvironment = null)
        {
            _userManager = userManager;
            _tipoEventoService = tipoeventoService;
            _estadosbrasilService = estadosbrasilService;
            _eventoService = eventoService;
            _inscricaoService = inscricaoService;
            _mapper = mapper;
            _areaInteresseService = areaInteresseService;
            _pessoaService = pessoaService;
            _subeventoService = subeventoService;
            _tipoInscricaoService = tipoInscricaoService;
            _webHostEnvironment = webHostEnvironment;
        }


        [Authorize(Roles = "ADMINISTRADOR")]
        [HttpGet]
        [Route("")]
        [Route("Index")]
        public ActionResult Index()
        {
            var listarEventos = _eventoService.GetAll().ToList();
            var listarEventosModel = listarEventos.Select(e => new EventoModel
            {
                Id = e.Id,
                DataInicio = e.DataInicio,
                Nome = e.Nome,
                Status = e.Status,
                IdTipoEvento = (uint)e.IdTipoEvento,
                NomeTipoEvento = _tipoEventoService.GetNomeById((uint)e.IdTipoEvento)

            }).ToList();

            return View(listarEventosModel);
        }

        [Authorize(Roles = "ADMINISTRADOR")]

        [HttpGet]
        [Route("Details/{id}")]
        public ActionResult Details(uint id)
        {
            Evento evento = _eventoService.Get(id);
            EventoModel eventoModel = _mapper.Map<EventoModel>(evento);
            return View(eventoModel);
        }

        [Authorize(Roles = "ADMINISTRADOR")]

        [HttpGet]
        [Route("Create")]
        public ActionResult Create()
        {
            var viewModel = new EventoModel
            {
                Status = "C"
            };
            CarregarDadosEventos(viewModel);

            return View(viewModel);
        }

        [Authorize(Roles = "ADMINISTRADOR")]

        [HttpPost]
        [Route("Create")]
        [ValidateAntiForgeryToken]
        public ActionResult Create(EventoModel eventoModel)
        {
            if (ModelState.IsValid)
            {
                byte[] fotoSource = null;
                if (eventoModel.ImagemPortal != null && eventoModel.ImagemPortal.Length > 0)
                {
                    using (var memoryStream = new MemoryStream())
                    {
                        eventoModel.ImagemPortal.CopyTo(memoryStream);

                        if (memoryStream.Length <= 65535)
                        {
                            fotoSource = memoryStream.ToArray();
                        }
                        else
                        {
                            ModelState.AddModelError(nameof(EventoModel.ImagemPortal), "O arquivo é muito grande. Deve ser menor que 64 KB.");
                            CarregarDadosEventos(eventoModel);
                            return View(eventoModel);
                        }
                    }
                }
                var evento = _mapper.Map<Evento>(eventoModel);
                if (fotoSource != null)
                {
                    evento.ImagemPortal = fotoSource;
                }

                var idsAreaInteresse = new List<uint>();
                if (eventoModel.IdAreaInteresses != null && eventoModel.IdAreaInteresses.Any())
                {
                    idsAreaInteresse.AddRange(eventoModel.IdAreaInteresses);
                }
                else if (eventoModel.IdAreaInteresse > 0)
                {
                    idsAreaInteresse.Add(eventoModel.IdAreaInteresse);
                }

                var idEventoCriado = _eventoService.Create(evento, idsAreaInteresse);
                if (idEventoCriado == 0 && evento.Id > 0)
                {
                    idEventoCriado = evento.Id;
                }

                TempData["SuccessMessage"] = $"Evento \"{evento.Nome}\" cadastrado com sucesso!";

                var acao = HttpContext?.Request?.HasFormContentType == true
                    ? Request.Form["acao"].ToString()
                    : null;
                if (string.Equals(acao, "associarGestor", StringComparison.OrdinalIgnoreCase) && idEventoCriado > 0)
                {
                    return RedirectToAction(nameof(CreateGestor), new { idEvento = idEventoCriado });
                }

                return RedirectToAction(nameof(Index));
            }

            CarregarDadosEventos(eventoModel);
            return View(eventoModel);
        }

        [Authorize(Roles = "ADMINISTRADOR")]

        [HttpGet]
        [Route("Edit/{id}")]
        public ActionResult Edit(uint id)
        {
            var evento = _eventoService.Get(id);
            if (evento == null)
            {
                return NotFound();
            }

            var viewModel = _mapper.Map<EventoModel>(evento);
            CarregarDadosEventos(viewModel);

            return View(viewModel);
        }


        [Authorize(Roles = "ADMINISTRADOR")]
        [HttpPost]
        [Route("Edit/{id}")]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(uint id, EventoModel viewModel)
        {
            if (ModelState.IsValid)
            {
                var eventoExistente = _eventoService.Get(id);
                if (eventoExistente == null)
                {
                    return NotFound();
                }

                eventoExistente.Nome = viewModel.Nome;
                eventoExistente.IdTipoEvento = viewModel.IdTipoEvento;
                eventoExistente.Estado = viewModel.Estado;
                eventoExistente.Status = viewModel.Status;

                var idsAreaInteresse = (viewModel.IdAreaInteresses != null && viewModel.IdAreaInteresses.Any())
                    ? viewModel.IdAreaInteresses
                    : (viewModel.IdAreaInteresse > 0
                        ? new List<uint> { viewModel.IdAreaInteresse }
                        : _eventoService.GetAreasInteresseByEventoId(id).Select(a => a.Id).ToList());

                if (_eventoService.Edit(eventoExistente, idsAreaInteresse))
                {
                    TempData["SuccessMessage"] = "Evento alterado com sucesso!";
                }
                else
                {
                    TempData["ErrorMessage"] = "Erro ao alterar o evento.";
                }

                _eventoService.AtualizarVagasDisponiveis(eventoExistente.Id);

                var acao = HttpContext?.Request?.HasFormContentType == true
                    ? Request.Form["acao"].ToString()
                    : null;
                if (string.Equals(acao, "associarGestor", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction(nameof(CreateGestor), new { idEvento = eventoExistente.Id });
                }

                return RedirectToAction(nameof(Index));
            }

            viewModel.Id = id;
            CarregarDadosEventos(viewModel);
            return View(viewModel);
        }


        [Authorize(Roles = "ADMINISTRADOR")]

        [HttpGet]
        [Route("Delete/{id}")]
        public ActionResult Delete(uint id)
        {
            var evento = _eventoService.Get(id);
            if (evento == null) return NotFound();
            var eventoModel = _mapper.Map<EventoModel>(evento);

            string nomeTipoEvento = _tipoEventoService.GetNomeById(evento.IdTipoEvento);
            eventoModel.NomeTipoEvento = nomeTipoEvento;

            return View(eventoModel);
        }


        [Authorize(Roles = "ADMINISTRADOR")]
        [HttpPost]
        [Route("Delete/{id}")]
        [Route("Delete")]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(uint id, EventoModel eventoModel)
        {
            if (id == 0 && eventoModel != null && eventoModel.Id > 0)
                id = eventoModel.Id;

            try
            {
                var evento = _eventoService.Get(id);
                if (evento == null)
                {
                    TempData["ErrorMessage"] = "Evento não encontrado.";
                    return RedirectToAction(nameof(Index));
                }

                _eventoService.Delete(id);
                TempData["SuccessMessage"] = $"Evento \"{evento.Nome}\" excluído com sucesso!";
                return RedirectToAction(nameof(Index));
            }
            catch (ServiceException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Não foi possível excluir o evento. Verifique se existem dependências ativas.";
                return RedirectToAction(nameof(Index));
            }
        }

        private static string MensagemPapelJaVinculado(int papel) => papel switch
        {
            2 => "A pessoa selecionada já é um gestor do evento.",
            3 => "A pessoa selecionada já é um colaborador do evento.",
            _ => "A pessoa selecionada já está inscrita como participante deste evento."
        };

        [Authorize(Roles = "ADMINISTRADOR")]

        [HttpGet]
        [Route("CreateGestor")]
        public ActionResult CreateGestor(uint idEvento)
        {
            return ExibirGestores(new GestoresEventoModel { IdEvento = idEvento });
        }

        [Authorize(Roles = "ADMINISTRADOR")]
        [HttpPost]
        [Route("CreateGestor")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateGestor(GestoresEventoModel model)
        {
            var idEvento = model.IdEvento;
            model.Evento = _eventoService.GetEventoSimpleDto(idEvento);
            if (model.Evento == null)
                return NotFound();

            if (!ModelState.IsValid)
                return ExibirGestores(model);

            var cpf = Util.Methods.RemoveNaoNumericos(model.Pessoa.Cpf);
            var pessoaExistente = _pessoaService.GetByCpf(cpf);
            if (pessoaExistente == null)
            {
                ModelState.AddModelError("Pessoa.Cpf", "CPF não encontrado no sistema.");
                return ExibirGestores(model);
            }

            var nomeDigitado = model.Pessoa.Nome.Trim();
            var nomeCadastro = pessoaExistente.Nome?.Trim() ?? "";
            var primeiroEspaco = nomeCadastro.IndexOf(' ');
            var nomeCurto = primeiroEspaco > 0
                ? nomeCadastro[..primeiroEspaco]
                : nomeCadastro[..Math.Min(20, nomeCadastro.Length)];
            var nomeCracha = string.IsNullOrWhiteSpace(pessoaExistente.NomeCracha)
                ? nomeCadastro
                : pessoaExistente.NomeCracha;
            nomeCracha = nomeCracha[..Math.Min(20, nomeCracha.Length)].Trim();
            if (!nomeDigitado.Equals(nomeCracha, StringComparison.OrdinalIgnoreCase) &&
                !nomeDigitado.StartsWith(nomeCurto, StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError("Pessoa.Nome", "Nome não confere com o cadastro do CPF informado.");

            if (!string.Equals(pessoaExistente.Email, model.Pessoa.Email, StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError("Pessoa.Email", "E-mail não confere com o cadastro do CPF informado.");

            if (!ModelState.IsValid)
                return ExibirGestores(model);

            var papel = _inscricaoService.GetPapelPessoaByEvento(pessoaExistente.Id, idEvento);
            if (papel is 2 or 3 or 4)
            {
                ModelState.AddModelError(string.Empty, MensagemPapelJaVinculado(papel));
                return ExibirGestores(model);
            }

            if (!await _pessoaService.CreatePessoaIdentityComPapelAsync(pessoaExistente, idEvento, 2))
            {
                ModelState.AddModelError(string.Empty, "Não foi possível vincular o gestor ao evento.");
                return ExibirGestores(model);
            }

            _eventoService.AtualizarVagasDisponiveis(idEvento);
            TempData["SuccessMessage"] = "Gestor vinculado ao evento.";
            return RedirectToAction(nameof(CreateGestor), new { idEvento });
        }

        private ActionResult ExibirGestores(GestoresEventoModel model)
        {
            model.Evento ??= _eventoService.GetEventoSimpleDto(model.IdEvento);
            if (model.Evento == null)
                return NotFound();

            model.Gestores = _inscricaoService.GetByEventoAndPapel(model.IdEvento, 2)
                .OrderBy(inscricao => inscricao.IdPessoaNavigation?.Nome)
                .ToList();
            return View(nameof(CreateGestor), model);
        }


        [Authorize(Roles = "GESTOR")]

        [HttpGet]
        [Route("CreateColaborador")]
        public ActionResult CreateColaborador(uint idEvento)
        {
            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEvento);

            if (gestor != null)
            {
                var gestorModel = new GestaoPapelModel
                {
                    Evento = _eventoService.GetEventoSimpleDto(idEvento),
                    Inscricoes = _inscricaoService.GetByEventoAndPapel(idEvento, 3),
                };
                return View(gestorModel);
            }
            else
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para criar um colaborador!";
                return RedirectToAction("GerenciarEvento", "Evento", new { idEvento = idEvento });
            }
        }


        [Authorize(Roles = "GESTOR")]
        [HttpPost]
        [Route("CreateColaborador")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateColaborador(GestaoPapelModel gestaoPapelModel)
        {
            var idEventoColaborador = gestaoPapelModel.Evento?.Id ?? 0;
            var gestorColaborador = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEventoColaborador);
            if (gestorColaborador == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para criar um colaborador!";
                return RedirectToAction("GerenciarEvento", "Evento", new { idEvento = idEventoColaborador });
            }

            if (ModelState.IsValid)
            {
                var pessoaExistente = _pessoaService.GetByCpf(gestaoPapelModel.Pessoa.Cpf);

                var idEvento = gestaoPapelModel.Evento.Id;
                if (pessoaExistente is null)
                {
                    var pessoa = new Pessoa
                    {
                        Cpf = Util.Methods.RemoveNaoNumericos(gestaoPapelModel.Pessoa.Cpf),
                        Nome = gestaoPapelModel.Pessoa.Nome,
                        NomeCracha = gestaoPapelModel.Pessoa.Nome.Length > 20 ? gestaoPapelModel.Pessoa.Nome.Substring(0, 20) : gestaoPapelModel.Pessoa.Nome,
                        Telefone1 = gestaoPapelModel.Pessoa.Telefone1,
                        Email = gestaoPapelModel.Pessoa.Email
                    };

                    var certo = _pessoaService.Create(pessoa);
       
                    if (certo > 0)
                    {
                        pessoa.Id = certo;
                        pessoaExistente = pessoa;
                        var sucesso = await _pessoaService.CreateAsync(pessoa);
                        if (sucesso is null)
                        {
                            ModelState.AddModelError("", "Erro ao tentar adicionar...");
                            gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(idEvento);
                            gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(idEvento, 3);
                            return View(gestaoPapelModel);
                        }

                    }
                    else
                    {
                        gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(gestaoPapelModel.Evento.Id);
                        gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(gestaoPapelModel.Evento.Id, 3);
                        return View(gestaoPapelModel);
                    }
                }
                var papel = _inscricaoService.GetPapelPessoaByEvento(pessoaExistente.Id, idEvento);

                if (papel is 2 or 3 or 4)
                {
                    ModelState.AddModelError(string.Empty, MensagemPapelJaVinculado(papel));
                    gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(idEvento);
                    gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(idEvento, 3);

                    return View(gestaoPapelModel);
                }

                await _pessoaService.CreatePessoaIdentityComPapelAsync(pessoaExistente, gestaoPapelModel.Evento.Id, 3);
                _eventoService.AtualizarVagasDisponiveis(idEvento);
                return RedirectToAction("CreateColaborador", new { idEvento });
            }
            if (gestaoPapelModel.Evento.Id > 0)
            {
                gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(gestaoPapelModel.Evento.Id);
                gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(gestaoPapelModel.Evento.Id, 3);
            }
            return View(gestaoPapelModel);

        }

        [Authorize(Roles = "GESTOR,COLABORADOR")]

        [HttpGet]
        [Route("CreateParticipante")]
        public ActionResult CreateParticipante(uint idEvento)
        {
            var evento = _eventoService.Get(idEvento);
            if (evento == null)
            {
                TempData.Clear();
                TempData["Message"] = "Evento não encontrado!";
                return RedirectToAction("Index", "Home");
            }

            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEvento);
            var colaborador = _inscricaoService.GetColaboradorInEvent(User.Identity.Name, idEvento);

            if (gestor == null && colaborador == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para criar um participante!";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }
            else
            {
                var gestorModel = new GestaoPapelModel
                {
                    Evento = _eventoService.GetEventoSimpleDto(idEvento),
                    Inscricoes = _inscricaoService.GetByEventoAndPapel(idEvento, 4),
                };
                return View(gestorModel);
            }
        }


        [Authorize(Roles = "GESTOR,COLABORADOR")]
        [HttpPost]
        [Route("CreateParticipante")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateParticipante(GestaoPapelModel gestaoPapelModel)
        {
            var eventoId = gestaoPapelModel?.Evento?.Id ?? 0;
            var gestorParticipante = _inscricaoService.GetGestorInEvent(User.Identity.Name, eventoId);
            var colaboradorParticipante = _inscricaoService.GetColaboradorInEvent(User.Identity.Name, eventoId);
            if (gestorParticipante == null && colaboradorParticipante == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para criar um participante!";
                return RedirectToAction("GerenciarEvento", new { idEvento = eventoId });
            }

            if (ModelState.IsValid)
            {
                var cpfLimpo = gestaoPapelModel.Pessoa?.Cpf?.Replace(".", "").Replace("-", "").Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(cpfLimpo))
                {
                    ModelState.AddModelError("Pessoa.Cpf", "Informe um CPF válido.");
                    gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(eventoId);
                    gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(eventoId, 4);
                    return View(gestaoPapelModel);
                }

                var pessoa = _pessoaService.GetByCpf(cpfLimpo) ?? _pessoaService.GetByCpf(gestaoPapelModel.Pessoa?.Cpf ?? string.Empty);

                if (pessoa != null && _inscricaoService.IsInscrito(pessoa.Id, eventoId))
                {
                    var papel = _inscricaoService.GetPapelPessoaByEvento(pessoa.Id, eventoId);
                    var mensagem = papel switch
                    {
                        2 => "A pessoa selecionada já é gestora deste evento.",
                        3 => "A pessoa selecionada já é colaboradora deste evento.",
                        4 => "A pessoa selecionada já é um participante.",
                        _ => "A pessoa selecionada já está vinculada a este evento."
                    };
                    ModelState.AddModelError(string.Empty, mensagem);
                    gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(eventoId);
                    gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(eventoId, 4);
                    return View(gestaoPapelModel);
                }

                var nome = pessoa?.Nome ?? gestaoPapelModel.Pessoa?.Nome ?? "Participante";
                var pessoaParaInscrever = pessoa ?? new Pessoa
                {
                    Cpf = cpfLimpo,
                    Nome = nome,
                    NomeCracha = !string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa?.NomeCracha)
                        ? gestaoPapelModel.Pessoa.NomeCracha
                        : (nome.Length > 20 ? nome.Substring(0, 20) : nome),
                    Telefone1 = gestaoPapelModel.Pessoa?.Telefone1,
                    Email = !string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa?.Email)
                        ? gestaoPapelModel.Pessoa.Email
                        : $"{cpfLimpo}@temp.com"
                };

                try
                {
                    await _pessoaService.CreatePessoaIdentityComPapelAsync(pessoaParaInscrever, eventoId, 4);
                    _eventoService.AtualizarVagasDisponiveis(eventoId);
                    TempData["SuccessMessage"] = $"Participante \"{nome}\" cadastrado com sucesso!";
                    return RedirectToAction("CreateParticipante", new { idEvento = eventoId });
                }
                catch (Exception ex)
                {
                    var msg = ex.InnerException?.Message ?? ex.Message;
                    ModelState.AddModelError(string.Empty, "Erro ao cadastrar participante: " + msg);
                    gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(eventoId);
                    gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(eventoId, 4);
                    return View(gestaoPapelModel);
                }
            }

            gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(eventoId);
            gestaoPapelModel.Inscricoes = _inscricaoService.GetByEventoAndPapel(eventoId, 4);
            return View(gestaoPapelModel);
        }

        [Authorize(Roles = "GESTOR,COLABORADOR")]
        [HttpGet]
        [Route("EditParticipante")]
        [Route("ManterParticipante")]
        public ActionResult EditParticipante(uint idEvento, uint idPessoa)
        {
            var evento = _eventoService.Get(idEvento);
            if (evento == null)
            {
                TempData.Clear();
                TempData["Message"] = "Evento não encontrado!";
                return RedirectToAction("Index", "Home");
            }

            var username = User.Identity?.Name ?? string.Empty;
            var cpfLimpo = username.Replace(".", "").Replace("-", "");

            var gestor = _inscricaoService.GetGestorInEvent(username, idEvento) ?? _inscricaoService.GetGestorInEvent(cpfLimpo, idEvento);
            var colaborador = _inscricaoService.GetColaboradorInEvent(username, idEvento) ?? _inscricaoService.GetColaboradorInEvent(cpfLimpo, idEvento);

            if (gestor == null && colaborador == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para editar um participante!";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }

            var pessoa = _pessoaService.Get(idPessoa);
            if (pessoa == null)
            {
                TempData.Clear();
                TempData["Message"] = "Participante não encontrado!";
                return RedirectToAction("CreateParticipante", new { idEvento });
            }

            var papel = _inscricaoService.GetPapelPessoaByEvento(idPessoa, idEvento);
            if (papel != 4)
            {
                TempData.Clear();
                TempData["Message"] = "A pessoa informada não é participante deste evento!";
                return RedirectToAction("CreateParticipante", new { idEvento });
            }

            var gestaoPapelModel = new GestaoPapelModel
            {
                Evento = _eventoService.GetEventoSimpleDto(idEvento),
                Pessoa = _mapper.Map<PessoaModel>(pessoa)
            };

            var inscricaoDoEvento = _inscricaoService.GetByEvento(idEvento)
                .FirstOrDefault(i => i.IdPessoa == idPessoa);
            if (!string.IsNullOrWhiteSpace(inscricaoDoEvento?.NomeCracha))
            {
                gestaoPapelModel.Pessoa.NomeCracha = inscricaoDoEvento.NomeCracha;
            }

            return View(gestaoPapelModel);
        }

        [Authorize(Roles = "GESTOR,COLABORADOR")]
        [HttpPost]
        [Route("EditParticipante")]
        [Route("ManterParticipante")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditParticipante(GestaoPapelModel gestaoPapelModel)
        {
            var eventoId = gestaoPapelModel?.Evento?.Id ?? 0;
            var idPessoa = gestaoPapelModel?.Pessoa?.Id ?? 0;

            var username = User.Identity?.Name ?? string.Empty;
            var cpfLimpo = username.Replace(".", "").Replace("-", "");

            var gestor = _inscricaoService.GetGestorInEvent(username, eventoId) ?? _inscricaoService.GetGestorInEvent(cpfLimpo, eventoId);
            var colaborador = _inscricaoService.GetColaboradorInEvent(username, eventoId) ?? _inscricaoService.GetColaboradorInEvent(cpfLimpo, eventoId);

            if (gestor == null && colaborador == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para editar um participante!";
                return RedirectToAction("GerenciarEvento", new { idEvento = eventoId });
            }

            var pessoaExistente = _pessoaService.Get(idPessoa);
            if (pessoaExistente == null)
            {
                TempData.Clear();
                TempData["Message"] = "Participante não encontrado para edição!";
                return RedirectToAction("CreateParticipante", new { idEvento = eventoId });
            }

            // A vítima precisa ser participante DESTE evento (mesma regra do GET):
            // sem isso, um gestor/colaborador do evento conseguiria sobrescrever
            // os dados globais de qualquer pessoa do banco via Pessoa.Id forjado.
            var papelVitima = _inscricaoService.GetPapelPessoaByEvento(idPessoa, eventoId);
            if (papelVitima != 4)
            {
                TempData.Clear();
                TempData["Message"] = "A pessoa informada não é participante deste evento!";
                return RedirectToAction("CreateParticipante", new { idEvento = eventoId });
            }

            if (gestaoPapelModel?.Pessoa != null)
            {
                gestaoPapelModel.Pessoa.Cpf = pessoaExistente.Cpf;
                ModelState.Remove("Pessoa.Cpf");
            }

            if (ModelState.IsValid)
            {
                pessoaExistente.Nome = gestaoPapelModel.Pessoa.Nome;
                pessoaExistente.Email = gestaoPapelModel.Pessoa.Email;
                pessoaExistente.Telefone1 = gestaoPapelModel.Pessoa.Telefone1;
                pessoaExistente.Telefone2 = gestaoPapelModel.Pessoa.Telefone2;
                pessoaExistente.NomeCracha = !string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.NomeCracha)
                    ? gestaoPapelModel.Pessoa.NomeCracha
                    : (pessoaExistente.Nome.Length > 20 ? pessoaExistente.Nome.Substring(0, 20) : pessoaExistente.Nome);
                pessoaExistente.Sexo = gestaoPapelModel.Pessoa.Sexo;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Cep))
                    pessoaExistente.Cep = gestaoPapelModel.Pessoa.Cep;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Estado))
                    pessoaExistente.Estado = gestaoPapelModel.Pessoa.Estado;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Cidade))
                    pessoaExistente.Cidade = gestaoPapelModel.Pessoa.Cidade;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Bairro))
                    pessoaExistente.Bairro = gestaoPapelModel.Pessoa.Bairro;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Rua))
                    pessoaExistente.Rua = gestaoPapelModel.Pessoa.Rua;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Numero))
                    pessoaExistente.Numero = gestaoPapelModel.Pessoa.Numero;
                if (!string.IsNullOrWhiteSpace(gestaoPapelModel.Pessoa.Complemento))
                    pessoaExistente.Complemento = gestaoPapelModel.Pessoa.Complemento;

                try
                {
                    await _pessoaService.Edit(pessoaExistente);
                    _inscricaoService.UpdateNomeCracha(idPessoa, eventoId, pessoaExistente.NomeCracha);
                    TempData["SuccessMessage"] = $"Participante \"{pessoaExistente.Nome}\" atualizado com sucesso!";
                    return RedirectToAction("CreateParticipante", new { idEvento = eventoId });
                }
                catch (Exception ex)
                {
                    var msg = ex.InnerException?.Message ?? ex.Message;
                    ModelState.AddModelError(string.Empty, "Erro ao atualizar participante: " + msg);
                }
            }

            gestaoPapelModel.Evento = _eventoService.GetEventoSimpleDto(eventoId);
            return View(gestaoPapelModel);
        }


        [Authorize(Roles = "GESTOR,COLABORADOR")]
        [HttpGet]
        [Route("CreateUsuario")]
        public ActionResult CreateUsuario(uint idEvento)
        {
            var evento = _eventoService.Get(idEvento);
            if (evento == null)
            {
                TempData.Clear();
                TempData["Message"] = "Evento não encontrado!";
                return RedirectToAction("Index", "Home");
            }

            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEvento);
            var colaborador = _inscricaoService.GetColaboradorInEvent(User.Identity.Name, idEvento);
            if (gestor == null && colaborador == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para criar um usuário!";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }

            var estados = _estadosbrasilService.GetAll().OrderBy(e => e.Nome);
            var viewModel = new PessoaModel
            {
                Estados = new SelectList(estados, "Estado", "Nome")
            };
            ViewBag.IdEvento = idEvento;
            return View("~/Views/Pessoa/CreateUsuario.cshtml", viewModel);
        }


        [Authorize(Roles = "GESTOR,COLABORADOR")]
        [HttpPost]
        [Route("CreateUsuario")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> CreateUsuario(PessoaModel viewModel, uint idEvento)
        {
            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEvento);
            var colaborador = _inscricaoService.GetColaboradorInEvent(User.Identity.Name, idEvento);
            if (gestor == null && colaborador == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para criar um usuário!";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }

            ViewBag.IdEvento = idEvento;
            if (ModelState.IsValid)
            {
                var nome = viewModel.Nome ?? string.Empty;
                var pessoa = new Pessoa
                {
                    Cpf = Util.Methods.RemoveNaoNumericos(viewModel.Cpf),
                    Nome = viewModel.Nome,
                    NomeCracha = nome.Length > 20 ? nome.Substring(0, 20) : nome,
                    Telefone1 = viewModel.Telefone1,
                    Email = viewModel.Email
                };
                var existe = _pessoaService.GetByCpf(pessoa.Cpf);
                if (existe != null)
                {
                    TempData["ErrorMessage"] = "Esse CPF já está associado a um usuário.";
                    return RedirectToAction(nameof(CreateUsuario), new { idEvento });
                }
                _pessoaService.Create(pessoa);
                await _pessoaService.CreateAsync(pessoa);
                var sucesso = await _pessoaService.CreatePessoaIdentityComPapelAsync(pessoa, 0, 4);
                if (sucesso)
                {
                    TempData["SuccessMessage"] = "Usuário cadastrado com sucesso!";
                }
                else
                {
                    TempData["ErrorMessage"] = "Erro ao cadastrar usuário.";
                }

                return RedirectToAction(nameof(CreateUsuario), new { idEvento });
            }

            var estados = _estadosbrasilService.GetAll().OrderBy(e => e.Nome);
            viewModel.Estados = new SelectList(estados, "Estado", "Nome");
            return View("~/Views/Pessoa/CreateUsuario.cshtml", viewModel);
        }


        [Authorize(Roles = "ADMINISTRADOR,GESTOR,COLABORADOR")]
        [HttpPost]
        [Route("DeletePessoaPapel")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeletePessoaPapel(uint idPessoa, uint idEvento, uint idPapel)
        {
            var pessoaLogada = _pessoaService.GetByCpf(User.Identity?.Name ?? string.Empty);
            var isAdminDelete = pessoaLogada != null && await _pessoaService.IsAdmAsync(pessoaLogada);
            var gestorDelete = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEvento);
            var colaboradorDelete = _inscricaoService.GetColaboradorInEvent(User.Identity.Name, idEvento);

            bool autorizado;
            switch (idPapel)
            {
                case 2:
                    autorizado = isAdminDelete;
                    break;
                case 3:
                    autorizado = gestorDelete != null;
                    break;
                case 4:
                    autorizado = gestorDelete != null || colaboradorDelete != null;
                    break;
                default:
                    autorizado = false;
                    break;
            }

            if (!autorizado)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para remover esta pessoa!";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }

            var pessoa = _pessoaService.Get(idPessoa);
            if (pessoa == null || string.IsNullOrEmpty(pessoa.Cpf))
            {
                TempData["Message"] = "Pessoa não encontrada para exclusão.";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }

            var cpf = pessoa.Cpf.Replace(".", "").Replace("-", "");

            await _inscricaoService.DeletePessoaPapelAsync(idPessoa, idEvento, idPapel, cpf);

            _eventoService.AtualizarVagasDisponiveis(idEvento);

            switch (idPapel)
            {
                case 2:
                    TempData["SuccessMessage"] = "Gestor removido do evento.";
                    return RedirectToAction("CreateGestor", new { idEvento });
                case 3:
                    return RedirectToAction("CreateColaborador", new { idEvento });
                case 4:
                    return RedirectToAction("CreateParticipante", new { idEvento });
                default:
                    return RedirectToAction("GerenciarEvento", new { idEvento }); ;
            }
        }

        [Authorize(Roles = "ADMINISTRADOR,GESTOR,COLABORADOR")]

        [HttpGet]
        [Route("GerenciarEventoListar")]
        public async Task<IActionResult> GerenciarEventoListar(bool adminRemovido = false)
        {
            string userCpf = null;
            uint idPapel = 0;     

            if (adminRemovido)
            {
               
                TempData["SuccessMessage"] = "Aviso: Seu cargo de administrador foi removido!";
                TempData["ToastTimeout"] = 5000;
            }
            
            if (User.Identity.IsAuthenticated)
            {
                userCpf = User.FindFirstValue(ClaimTypes.Name);
                var user = await _userManager.GetUserAsync(User);

                if (user != null)
                {
                    var roles = await _userManager.GetRolesAsync(user);
                    var perfilAtivo = HttpContext.Session.GetString("PerfilAtivo");
                    idPapel = _eventoService.VerificarPerfilAtual(roles, perfilAtivo, idPapel);
                }
            }

            IEnumerable<Evento> listarEventos;
            if (idPapel == 1)
            {
                listarEventos = _eventoService.GetAll();
            }
            else
            {
                listarEventos = _eventoService.GetEventByCpf(userCpf, idPapel);
            }

            var eventosList = listarEventos.ToList();
            var tiposEvento = _tipoEventoService.GetAll().ToDictionary(t => t.Id, t => t.Nome);

            var listarEventosModel = eventosList.Select(e => new EventoModel
            {
                Id = e.Id,
                DataInicio = e.DataInicio,
                Nome = e.Nome,
                Status = e.Status,
                IdTipoEvento = (uint)e.IdTipoEvento,
                NomeTipoEvento = tiposEvento.ContainsKey((uint)e.IdTipoEvento) ? tiposEvento[(uint)e.IdTipoEvento] : "Tipo não encontrado"
            })
            .OrderByDescending(e => e.DataInicio)
            .ToList();

            return View(listarEventosModel);
        }

        [Authorize(Roles = "ADMINISTRADOR,GESTOR,COLABORADOR")]

        [HttpGet]
        [Route("GerenciarEvento")]
        public IActionResult GerenciarEvento([FromQuery] uint idEvento)
        {
            if (idEvento == 0)
            {
                return RedirectToAction("GerenciarEventoListar");
            }

            Evento evento = _eventoService.Get(idEvento);
            if (evento == null)
            {
                TempData.Clear();
                TempData["ErrorMessage"] = "Evento não encontrado!";
                return RedirectToAction(nameof(GerenciarEventoListar));
            }

            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, idEvento);
            var colaborador = _inscricaoService.GetColaboradorInEvent(User.Identity.Name, idEvento);
            var isAdmin = User.IsInRole("ADMINISTRADOR");

            if (!isAdmin && gestor == null && colaborador == null)
            {
                TempData.Clear();
                TempData["ErrorMessage"] = "Você não tem permissão para gerenciar este evento!";
                return RedirectToAction(nameof(GerenciarEventoListar));
            }
            else
            {
                ViewData["EventoId"] = idEvento;
                ViewData["GestorVinculado"] = gestor != null;
                ViewData["ParticipacaoEquipe"] = gestor != null || colaborador != null;
                var viewModel = new GerenciarEventoModel()
                {
                    Evento = _mapper.Map<EventoModel>(evento),
                    Subeventos = _subeventoService.GetByIdEvento(idEvento)
                };
                return View(viewModel);
            }
        }

        [Authorize(Roles = "ADMINISTRADOR,GESTOR")]
        [HttpGet]
        [Route("Dashboard")]
        public IActionResult Dashboard([FromQuery] uint idEvento, [FromQuery] uint? idSubevento, [FromQuery] uint? idTipoInscricao, [FromQuery] DateTime? dataInicio, [FromQuery] DateTime? dataFim, [FromQuery] string aba = "financas", [FromQuery] string formato = "")
        {
            if (idEvento == 0)
                return RedirectToAction("GerenciarEventoListar");

            var evento = _eventoService.Get(idEvento);
            if (evento == null)
            {
                TempData["Message"] = "Evento não encontrado!";
                return RedirectToAction("Index", "Home");
            }

            var isAdmin = User.IsInRole("ADMINISTRADOR");
            var gestor = _inscricaoService.GetGestorInEvent(User.Identity?.Name ?? string.Empty, idEvento);
            if (!isAdmin && gestor == null)
            {
                TempData["Message"] = "Você não tem permissão para ver o dashboard deste evento!";
                return RedirectToAction("GerenciarEvento", new { idEvento });
            }

            aba = aba == "operacao" ? "operacao" : "financas";
            if (dataInicio.HasValue && dataFim.HasValue && dataInicio.Value.Date > dataFim.Value.Date)
            {
                TempData["Message"] = "Período inválido: a data inicial é posterior à data final. Filtros de data ignorados.";
                dataInicio = null;
                dataFim = null;
            }
            var filtros = new DashboardFiltrosDTO
            {
                IdSubevento = idSubevento,
                IdTipoInscricao = idTipoInscricao,
                DataInicio = dataInicio,
                DataFim = dataFim
            };

            var financeiro = _eventoService.GetDashboardFinanceiro(idEvento, filtros);
            var operacao = _eventoService.GetDashboardOperacao(idEvento, filtros);

            var contexto = new DashboardCsvContext
            {
                IdEvento = idEvento,
                NomeEvento = evento.Nome,
                Status = evento.Status,
                IdSubevento = idSubevento,
                IdTipoInscricao = idTipoInscricao,
                DataInicio = dataInicio,
                DataFim = dataFim
            };

            if (formato == "csv")
            {
                var csv = DashboardCsvExporter.Gerar(contexto, financeiro, operacao);
                var nomeArquivo = DashboardCsvExporter.NomeArquivo(evento.Nome, idEvento, contexto.GeradoEm);
                return File(csv, "text/csv; charset=utf-8", nomeArquivo);
            }

            var subeventos = _subeventoService.GetByIdEvento(idEvento).OrderBy(s => s.Nome).ToList();
            var tipos = _tipoInscricaoService?.GetByEvento(idEvento).OrderBy(t => t.Nome).ToList()
                ?? new List<Tipoinscricao>();

            return View(new DashboardEventoViewModel
            {
                IdEvento = idEvento,
                NomeEvento = evento.Nome,
                Status = evento.Status,
                IdSubevento = idSubevento,
                IdTipoInscricao = idTipoInscricao,
                DataInicio = dataInicio,
                DataFim = dataFim,
                Aba = aba,
                Financeiro = financeiro,
                Operacao = operacao,
                CsvPreview = DashboardCsvExporter.GerarLinhas(contexto, financeiro, operacao),
                Subeventos = new SelectList(subeventos, "Id", "Nome", idSubevento),
                TiposInscricao = new SelectList(tipos, "Id", "Nome", idTipoInscricao)
            });
        }

        [Authorize(Roles = "GESTOR")]
        [HttpGet]
        [Route("GestorEditarEvento/{id}")]
        public ActionResult GestorEditarEvento(uint id)
        {
            var evento = _eventoService.Get(id);
            if (evento == null)
            {
                return NotFound();
            }

            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, id);
            if (gestor == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para editar este evento!";
                return RedirectToAction("GerenciarEvento", new { idEvento = id });
            }

            var viewModel = _mapper.Map<EventoModel>(evento);
            var todasAreasInteresse = _areaInteresseService.GetAll().OrderBy(a => a.Nome);
            viewModel.AreaInteresse = new SelectList(todasAreasInteresse, "Id", "Nome");

            var areasInteresseAssociadas = _eventoService.GetAreasInteresseByEventoId(id);
            viewModel.IdAreaInteresses = areasInteresseAssociadas.Select(a => a.Id).ToList();

            var estados = _estadosbrasilService.GetAll().OrderBy(e => e.Nome);
            var tiposEventos = _tipoEventoService.GetAll().OrderBy(t => t.Nome);

            viewModel.Estados = new SelectList(estados, "Estado", "Nome", viewModel.Estado);
            viewModel.TiposEventos = new SelectList(tiposEventos, "Id", "Nome", viewModel.IdTipoEvento);

            return View(viewModel);
        }

        [HttpPost]
        [Route("GestorEditarEvento/{id}")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "GESTOR")]
        public ActionResult GestorEditarEvento(uint id, EventoModel viewModel)
        {
            var gestor = _inscricaoService.GetGestorInEvent(User.Identity.Name, id);
            if (gestor == null)
            {
                TempData.Clear();
                TempData["Message"] = "Você não tem permissão para editar este evento!";
                return RedirectToAction("GerenciarEvento", new { idEvento = id });
            }

            if (ModelState.IsValid)
            {
                byte[] fotoSource = null;
                if (viewModel.ImagemPortal != null && viewModel.ImagemPortal.Length > 0)
                {
                    using (var memoryStream = new MemoryStream())
                    {
                        viewModel.ImagemPortal.CopyTo(memoryStream);
                        if (memoryStream.Length <= 65535)
                        {
                            fotoSource = memoryStream.ToArray();
                        }
                        else
                        {
                            ModelState.AddModelError(nameof(EventoModel.ImagemPortal), "O arquivo é muito grande. Deve ser menor que 64 KB.");
                            viewModel.Id = id;
                            CarregarDadosEventos(viewModel);
                            return View(viewModel);
                        }
                    }
                }

                var evento = _eventoService.Get(id);
                if (evento == null) return NotFound();

                _mapper.Map(viewModel, evento);

                if (fotoSource != null)
                {
                    evento.ImagemPortal = fotoSource;
                }

                var idsAreaInteresse = viewModel.IdAreaInteresses ?? new List<uint>();
               

                if (_eventoService.Edit(evento, idsAreaInteresse))
                {
                    TempData["SuccessMessage"] = "Evento alterado com sucesso!";
                }
                else
                {
                    TempData["ErrorMessage"] = "Erro ao alterar o evento.";
                }
                _eventoService.AtualizarVagasDisponiveis(evento.Id);

                return RedirectToAction("GerenciarEvento", new { idEvento = id });
            }

            viewModel.Id = id;
            CarregarDadosEventos(viewModel);
            return View(viewModel);
        }

        private const string CapaFallbackSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 480 270\"><defs><linearGradient id=\"bg\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"100%\"><stop offset=\"0%\" stop-color=\"#18209E\"/><stop offset=\"55%\" stop-color=\"#232ED0\"/><stop offset=\"100%\" stop-color=\"#3743E6\"/></linearGradient></defs><rect width=\"480\" height=\"270\" fill=\"url(#bg)\"/><circle cx=\"420\" cy=\"36\" r=\"114\" fill=\"#F3D058\" opacity=\"0.2\"/><circle cx=\"48\" cy=\"252\" r=\"102\" fill=\"#FFFFFF\" opacity=\"0.16\"/><path d=\"M0 210 Q 168 144 312 210 T 480 168\" fill=\"none\" stroke=\"#F3D058\" stroke-width=\"3.5\" opacity=\"0.35\"/><rect x=\"152\" y=\"96\" width=\"176\" height=\"60\" rx=\"18\" fill=\"#FFFFFF\" opacity=\"0.96\"/><text x=\"240\" y=\"136\" text-anchor=\"middle\" font-family=\"'Plus Jakarta Sans','Segoe UI',sans-serif\" font-size=\"28\" font-weight=\"800\" fill=\"#232ED0\">Boralá</text><text x=\"240\" y=\"184\" text-anchor=\"middle\" font-family=\"'Inter','Segoe UI',sans-serif\" font-size=\"13\" font-weight=\"600\" fill=\"#E0E7FF\">Portal de Eventos</text></svg>";

        [AllowAnonymous]
        [HttpGet("Capa/{id}")]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
        public IActionResult Capa(uint id)
        {
            var imagem = _eventoService.GetImagemPortal(id);
            var contentType = imagem != null && imagem.Length > 0
                ? DetectarContentTypeImagem(imagem)
                : null;

            if (imagem != null && contentType != null)
            {
                return File(imagem, contentType);
            }

            if (!string.IsNullOrEmpty(_webHostEnvironment?.WebRootPath))
            {
                var evento = _eventoService.Get(id);
                var nomeTipo = evento?.IdTipoEvento != null
                    ? _tipoEventoService.GetNomeById(evento.IdTipoEvento)
                    : null;
                var arquivo = ResolverArquivoCapaPadrao(id, evento?.Nome, evento?.Descricao, nomeTipo, evento?.IdTipoEvento);
                var caminho = Path.Combine(_webHostEnvironment.WebRootPath, "Imagens_Eventos", "capas", arquivo);
                if (System.IO.File.Exists(caminho))
                {
                    return PhysicalFile(caminho, "image/jpeg");
                }
            }

            return Content(CapaFallbackSvg, "image/svg+xml; charset=utf-8");
        }

        [NonAction]
        public static string ResolverArquivoCapaPadrao(uint id, string? nomeEvento, string? descricao, string? nomeTipo, uint? idTipoEvento)
        {
            var texto = $"{nomeEvento} {descricao}".ToLowerInvariant();
            var tipo = (nomeTipo ?? string.Empty).ToLowerInvariant();

            if (ContemAlgum(texto, "stand-up", "standup", "comédia", "comedia", "humor"))
                return "evt-standup.jpg";
            if (ContemAlgum(texto, "teatro", "peça", "peca", "cênic", "cenic", "espetáculo", "espetaculo"))
                return "evt-teatro.jpg";
            if (ContemAlgum(texto, "coral", "sinfônic", "sinfonic", "orquestra", "religios"))
                return "evt-coral.jpg";
            if (ContemAlgum(texto, "show", "música", "musica", "jazz", "rock", "banda", "som da orla", "festival musical"))
                return "evt-show-jazz.jpg";
            if (ContemAlgum(texto, "cultural", "folclór", "folclor", "patrimônio", "patrimonio", "literatura", "arte", "bordado", "feira", "agrícol", "agricol", "agronegócio", "agronegocio", "milho"))
                return "evt-cultural.jpg";
            if (ContemAlgum(texto, "saúde", "saude", "enfermagem", "odontologia", "medicina", "veterinária", "veterinaria", "clínic", "clinic", "hospitalar"))
                return "evt-simposio.jpg";
            if (ContemAlgum(texto, "oficina", "design", "ux", "acessibilidade", "empreendedor", "prátic", "pratic", "educação", "educacao"))
                return "evt-oficina.jpg";
            if (ContemAlgum(texto, "tecnologia", "inovação", "inovacao", "inteligência artificial", "computação", "computacao", "software", "direito digital", "lgpd", "energias", "industrial", "logístico", "logistico", "meio ambiente", "sustentabilidade"))
                return id % 2 == 0 ? "evt-forum-ux.jpg" : "hero-congresso.jpg";

            bool par = id % 2 == 0;
            if (tipo.Contains("show") || idTipoEvento == 6)
                return par ? "evt-show-jazz.jpg" : "evt-cultural.jpg";
            if (tipo.Contains("workshop") || idTipoEvento == 5)
                return par ? "evt-workshop.jpg" : "evt-oficina.jpg";
            if (tipo.Contains("congresso") || idTipoEvento == 4)
                return par ? "hero-congresso.jpg" : "evt-forum-ux.jpg";
            if (tipo.Contains("simp") || idTipoEvento == 3)
                return par ? "evt-simposio.jpg" : "evt-forum-ux.jpg";
            if (tipo.Contains("mini") || tipo.Contains("curso") || idTipoEvento == 2)
                return par ? "evt-oficina.jpg" : "evt-workshop.jpg";
            if (tipo.Contains("palestra") || idTipoEvento == 1)
                return par ? "evt-forum-ux.jpg" : "hero-congresso.jpg";

            return par ? "hero-congresso.jpg" : "evt-simposio.jpg";
        }

        private static bool ContemAlgum(string texto, params string[] termos)
        {
            foreach (var termo in termos)
            {
                if (texto.Contains(termo, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static string? DetectarContentTypeImagem(byte[] dados)
        {
            if (dados.Length >= 3 && dados[0] == 0xFF && dados[1] == 0xD8 && dados[2] == 0xFF)
                return "image/jpeg";
            if (dados.Length >= 8 && dados[0] == 0x89 && dados[1] == 0x50 && dados[2] == 0x4E && dados[3] == 0x47
                && dados[4] == 0x0D && dados[5] == 0x0A && dados[6] == 0x1A && dados[7] == 0x0A)
                return "image/png";
            if (dados.Length >= 6 && dados[0] == 0x47 && dados[1] == 0x49 && dados[2] == 0x46 && dados[3] == 0x38)
                return "image/gif";
            if (dados.Length >= 12 && dados[0] == 0x52 && dados[1] == 0x49 && dados[2] == 0x46 && dados[3] == 0x46
                && dados[8] == 0x57 && dados[9] == 0x45 && dados[10] == 0x42 && dados[11] == 0x50)
                return "image/webp";
            if (dados.Length >= 2 && dados[0] == 0x42 && dados[1] == 0x4D)
                return "image/bmp";
            if (dados.Length >= 4 && ((dados[0] == 0x49 && dados[1] == 0x49 && dados[2] == 0x2A && dados[3] == 0x00)
                || (dados[0] == 0x4D && dados[1] == 0x4D && dados[2] == 0x00 && dados[3] == 0x2A)))
                return "image/tiff";
            return null;
        }

        private void CarregarDadosEventos(EventoModel viewModel)
        {
            var estados = _estadosbrasilService.GetAll().OrderBy(e => e.Nome);
            var tiposEventos = _tipoEventoService.GetAll().OrderBy(t => t.Nome);
            var areaInteresse = _areaInteresseService.GetAll().OrderBy(a => a.Nome);

            viewModel.Estados = new SelectList(estados, "Estado", "Nome", viewModel.Estado);
            viewModel.TiposEventos = new SelectList(tiposEventos, "Id", "Nome", viewModel.IdTipoEvento);
            viewModel.AreaInteresse = new SelectList(areaInteresse, "Id", "Nome", viewModel.IdAreaInteresses);

            if (string.IsNullOrEmpty(viewModel.ImagemPortalBase64) && viewModel.Id > 0)
            {
                var eventoExistente = _eventoService.Get(viewModel.Id);
                if (eventoExistente?.ImagemPortal != null && eventoExistente.ImagemPortal.Length > 0)
                {
                    viewModel.ImagemPortalBase64 = Convert.ToBase64String(eventoExistente.ImagemPortal);
                }
            }
        }
    }
}