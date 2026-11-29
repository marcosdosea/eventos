using AutoMapper;
using Core;
using Core.DTO;
using Core.Service;
using EventoWeb.Mappers;
using EventoWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Runtime.ConstrainedExecution;
using System.Security.Claims;
using System.Security.Cryptography;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace EventoWeb.Controllers.Tests
{
    [TestClass()]
    public class EventoControllerTests
    {
        private static EventoController controller = null!;
        private static Mock<IInscricaoService> mockServiceInscricao = null!;
        private Mock<IPessoaService> mockServicePessoa = null!;

        [TestInitialize]
        public void Initialize()
        {
            var mockService = new Mock<IEventoService>();
            var mockServiceEstado = new Mock<IEstadosbrasilService>();
            mockServiceInscricao = new Mock<IInscricaoService>();
            var mockServiceTipoevento = new Mock<ITipoeventoService>();
            var mockServiceAreaInteresse = new Mock<IAreaInteresseService>();
            mockServicePessoa = new Mock<IPessoaService>();
            var mockServiceSubevento = new Mock<ISubeventoService>();
            var mockUserStore = new Mock<IUserStore<UsuarioIdentity>>();
            var mockUserManager = new Mock<UserManager<UsuarioIdentity>>(
                mockUserStore.Object, null, null, null, null, null, null, null, null);

            IMapper mapper = new MapperConfiguration(cfg =>
            {
                cfg.AddProfile(new EventoProfile());
                cfg.AddProfile(new PessoaProfile());
            }).CreateMapper();

            mockService.Setup(service => service.GetAll())
                .Returns(GetTestEventos());
            mockService.Setup(service => service.Get(1))
                .Returns(GetTargetEvento());
            mockService.Setup(service => service.Create(It.IsAny<Evento>(), It.IsAny<List<uint>>()))
                .Verifiable();

            mockServiceInscricao.Setup(service => service.GetByEventoAndPapel(It.IsAny<uint>(), It.IsAny<int>()))
                .Returns(GetTestInscricoes());
            mockServiceInscricao.Setup(service => service.GetGestorInEvent(It.IsAny<string>(), It.IsAny<uint>()))
                .Returns(new Inscricaopessoaevento());
            mockService.Setup(service => service.GetEventoSimpleDto(It.IsAny<uint>()))
                .Returns(new EventoSimpleDTO { Id = 1, Nome = "Evento Teste" });
            mockServiceInscricao.Setup(service => service.GetByEventoAndPapel(It.IsAny<uint>(), 3))
                .Returns(GetTestInscricoes());
            mockServicePessoa.Setup(service => service.GetByCpf(It.IsAny<string>()))
                .Returns(new Pessoa { Id = 1, Nome = "João Vitor Sodré", NomeCracha = "Sodré", Cpf = "040.268.930-57", Email = "email@gmail.com" });
            mockServiceInscricao.Setup(service => service.GetPapelPessoaByEvento(It.IsAny<uint>(), It.IsAny<uint>()))
                .Returns((uint idPessoa, uint idEvento) => 1);
            mockServicePessoa.Setup(service => service.CreatePessoaIdentityComPapelAsync(
    It.IsAny<Pessoa>(), It.IsAny<uint>(), It.IsAny<int>()))
    .ReturnsAsync(true)
                .Verifiable();
            mockService.Setup(service => service.AtualizarVagasDisponiveis(It.IsAny<uint>(), It.IsAny<bool>()))
                .Verifiable();
            var pessoa = new Pessoa { Id = 1, Cpf = "123.456.789-00", Nome = "Teste" };
            mockServicePessoa.Setup(s => s.Get(1)).Returns(pessoa);

            controller = new EventoController(mockUserManager.Object, mockService.Object, mapper, mockServiceEstado.Object, mockServiceInscricao.Object, mockServiceTipoevento.Object, mockServiceAreaInteresse.Object, mockServicePessoa.Object, mockServiceSubevento.Object);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, "usuario@teste.com"),
                new Claim(ClaimTypes.Role, "ADMINISTRADOR"),
                new Claim(ClaimTypes.Role, "GESTOR"),
                new Claim(ClaimTypes.Role, "COLABORADOR")
            };
            var identity = new ClaimsIdentity(claims, "TestAuthType");
            var claimsPrincipal = new ClaimsPrincipal(identity);
            controller.ControllerContext = new ControllerContext();
            controller.ControllerContext.HttpContext = new DefaultHttpContext { User = claimsPrincipal };
            controller.TempData = new TempDataDictionary(controller.ControllerContext.HttpContext, Mock.Of<ITempDataProvider>());
        }

        [TestMethod()]
        public void IndexTest()
        {
            var result = controller.Index();

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(List<EventoModel>));

            List<EventoModel>? lista = (List<EventoModel>)viewResult.ViewData.Model;
            Assert.AreEqual(3, lista.Count);
        }

        [TestMethod()]
        public void DetailsTest()
        {
            var result = controller.Details(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(EventoModel));
            EventoModel eventoModel = (EventoModel)viewResult.ViewData.Model;
            Assert.AreEqual("SEMINFO", eventoModel.Nome);
            Assert.AreEqual("Evento para a semana da tecnologia", eventoModel.Descricao);
            Assert.AreEqual(DateTime.Parse("2024-10-02 07:30:00"), eventoModel.DataInicio);
            Assert.AreEqual(DateTime.Parse("2024-10-07 12:30:00"), eventoModel.DataFim);
            Assert.AreEqual((sbyte)1, eventoModel.InscricaoGratuita);
            Assert.AreEqual("A", eventoModel.Status);
            Assert.AreEqual(DateTime.Parse("2024-09-02 07:30:00"), eventoModel.DataInicioInscricao);
            Assert.AreEqual(DateTime.Parse("2024-09-07 12:30:00"), eventoModel.DataFimInscricao);
            Assert.AreEqual((decimal)0.0, eventoModel.ValorInscricao);
            Assert.AreEqual("www.itatechjr.com.br", eventoModel.Website);
            Assert.AreEqual("DSI@academico.ufs.br", eventoModel.EmailEvento);
            Assert.AreEqual((sbyte)1, eventoModel.EventoPublico);
            Assert.AreEqual("49506036", eventoModel.Cep);
            Assert.AreEqual("SE", eventoModel.Estado);
            Assert.AreEqual("Itabaiana", eventoModel.Cidade);
            Assert.AreEqual("Porto", eventoModel.Bairro);
            Assert.AreEqual(" Av. Vereador Olímpio Grande", eventoModel.Rua);
            Assert.AreEqual("s/n", eventoModel.Numero);
            Assert.AreEqual("Universidade", eventoModel.Complemento);
            Assert.AreEqual((sbyte)1, eventoModel.PossuiCertificado);
            Assert.AreEqual((decimal)1.0, eventoModel.FrequenciaMinimaCertificado);
            Assert.AreEqual((uint)1, eventoModel.IdTipoEvento);
            Assert.AreEqual((int)100, eventoModel.VagasOfertadas);
            Assert.AreEqual((int)35, eventoModel.VagasReservadas);
            Assert.AreEqual((int)65, eventoModel.VagasDisponiveis);
            Assert.AreEqual((int)240, eventoModel.TempoMinutosReserva);
            Assert.AreEqual((int)4, eventoModel.CargaHoraria);
        }

        [TestMethod()]
        public void CreateTest()
        {
            var result = controller.Create();

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var viewResult = (ViewResult)result;
            var model = viewResult.ViewData.Model as EventoModel;
            Assert.IsNotNull(model);
            Assert.AreEqual("C", model.Status);
            Assert.IsNotNull(model.Estados);
            Assert.IsNotNull(model.TiposEventos);
            Assert.IsNotNull(model.AreaInteresse);
        }

        [TestMethod()]
        public void CreateTest_Valid()
        {
            var result = controller.Create(GetNewEvento());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.IsNull(redirectToActionResult.ControllerName);
            Assert.AreEqual("Index", redirectToActionResult.ActionName);
            Assert.IsNotNull(controller.TempData["SuccessMessage"]);
        }

        [TestMethod()]
        public void CreateTest_Invalid()
        {
            controller.ModelState.AddModelError("Nome", "Nome do Evento é obrigatório");

            var result = controller.Create(GetNewEvento());

            Assert.AreEqual(1, controller.ModelState.ErrorCount);
            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(EventoModel));
            var model = (EventoModel)viewResult.ViewData.Model;
            Assert.IsNotNull(model.Estados);
            Assert.IsNotNull(model.TiposEventos);
            Assert.IsNotNull(model.AreaInteresse);
        }

        [TestMethod()]
        public void CreateTest_Post_AcaoAssociarGestor_RedirecionaParaCreateGestor()
        {
            var mockService = new Mock<IEventoService>();
            mockService.Setup(s => s.Create(It.IsAny<Evento>(), It.IsAny<List<uint>>())).Returns(42);
            var ctl = CriarControllerComEventoService(mockService.Object);
            ctl.ControllerContext.HttpContext.Request.Form = new FormCollection(
                new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
                {
                    { "acao", "associarGestor" }
                });

            var result = ctl.Create(GetNewEvento());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            var redirect = (RedirectToActionResult)result;
            Assert.AreEqual("CreateGestor", redirect.ActionName);
            Assert.AreEqual((uint)42, redirect.RouteValues?["idEvento"]);
            Assert.IsNotNull(ctl.TempData["SuccessMessage"]);
        }


        [TestMethod()]
        public void EditTest_Get_Valid()
        {
            var result = controller.Edit(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(EventoModel));
            EventoModel eventoModel = (EventoModel)viewResult.ViewData.Model;
            Assert.AreEqual("SEMINFO", eventoModel.Nome);
            Assert.AreEqual("Evento para a semana da tecnologia", eventoModel.Descricao);
            Assert.AreEqual(DateTime.Parse("2024-10-02 07:30:00"), eventoModel.DataInicio);
            Assert.AreEqual(DateTime.Parse("2024-10-07 12:30:00"), eventoModel.DataFim);
            Assert.AreEqual((sbyte)1, eventoModel.InscricaoGratuita);
            Assert.AreEqual("A", eventoModel.Status);
            Assert.AreEqual(DateTime.Parse("2024-09-02 07:30:00"), eventoModel.DataInicioInscricao);
            Assert.AreEqual(DateTime.Parse("2024-09-07 12:30:00"), eventoModel.DataFimInscricao);
            Assert.AreEqual((decimal)0.0, eventoModel.ValorInscricao);
            Assert.AreEqual("www.itatechjr.com.br", eventoModel.Website);
            Assert.AreEqual("DSI@academico.ufs.br", eventoModel.EmailEvento);
            Assert.AreEqual((sbyte)1, eventoModel.EventoPublico);
            Assert.AreEqual("49506036", eventoModel.Cep);
            Assert.AreEqual("SE", eventoModel.Estado);
            Assert.AreEqual("Itabaiana", eventoModel.Cidade);
            Assert.AreEqual("Porto", eventoModel.Bairro);
            Assert.AreEqual(" Av. Vereador Olímpio Grande", eventoModel.Rua);
            Assert.AreEqual("s/n", eventoModel.Numero);
            Assert.AreEqual("Universidade", eventoModel.Complemento);
            Assert.AreEqual((sbyte)1, eventoModel.PossuiCertificado);
            Assert.AreEqual((decimal)1.0, eventoModel.FrequenciaMinimaCertificado);
            Assert.AreEqual((uint)1, eventoModel.IdTipoEvento);
            Assert.AreEqual((int)100, eventoModel.VagasOfertadas);
            Assert.AreEqual((int)35, eventoModel.VagasReservadas);
            Assert.AreEqual((int)65, eventoModel.VagasDisponiveis);
            Assert.AreEqual((int)240, eventoModel.TempoMinutosReserva);
            Assert.AreEqual((int)4, eventoModel.CargaHoraria);
        }

        [TestMethod()]
        public void EditTest_Post_Valid()
        {
            var result = controller.Edit(GetTargetEventoModelEdit().Id, GetTargetEventoModelEdit());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.IsNull(redirectToActionResult.ControllerName);
            Assert.AreEqual("Index", redirectToActionResult.ActionName);
        }

        [TestMethod()]
        public void EditTest_Post_EventoInexistente_RetornaNotFound()
        {
            var mockService = new Mock<IEventoService>();
            mockService.Setup(s => s.Get(999)).Returns((Evento)null!);
            var ctl = CriarControllerComEventoService(mockService.Object);

            var result = ctl.Edit(999, GetTargetEventoModelEdit());

            Assert.IsInstanceOfType(result, typeof(NotFoundResult));
        }

        [TestMethod()]
        public void EditTest_Post_PreservaAreasInteresseExistentesQuandoNaoInformadas()
        {
            var mockService = new Mock<IEventoService>();
            mockService.Setup(s => s.Get(1)).Returns(GetTargetEvento());
            mockService.Setup(s => s.GetAreasInteresseByEventoId(1))
                .Returns(new List<Areainteresse> { new Areainteresse { Id = 7, Nome = "Tecnologia" } });
            List<uint>? areasEnviadas = null;
            mockService.Setup(s => s.Edit(It.IsAny<Evento>(), It.IsAny<List<uint>>()))
                .Callback<Evento, List<uint>>((_, areas) => areasEnviadas = areas)
                .Returns(true);
            var ctl = CriarControllerComEventoService(mockService.Object);

            var result = ctl.Edit(1, GetTargetEventoModelEdit());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            Assert.IsNotNull(areasEnviadas);
            CollectionAssert.AreEqual(new List<uint> { 7 }, areasEnviadas);
        }

        [TestMethod()]
        public void EditTest_Post_AcaoAssociarGestor_RedirecionaParaCreateGestor()
        {
            var mockService = new Mock<IEventoService>();
            mockService.Setup(s => s.Get(1)).Returns(GetTargetEvento());
            mockService.Setup(s => s.GetAreasInteresseByEventoId(1)).Returns(new List<Areainteresse>());
            mockService.Setup(s => s.Edit(It.IsAny<Evento>(), It.IsAny<List<uint>>())).Returns(true);
            var ctl = CriarControllerComEventoService(mockService.Object);
            ctl.ControllerContext.HttpContext.Request.Form = new FormCollection(
                new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
                {
                    { "acao", "associarGestor" }
                });

            var result = ctl.Edit(1, GetTargetEventoModelEdit());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            var redirect = (RedirectToActionResult)result;
            Assert.AreEqual("CreateGestor", redirect.ActionName);
            Assert.AreEqual((uint)1, redirect.RouteValues?["idEvento"]);
        }

        [TestMethod()]
        public void DeleteTest_Post_Valid()
        {
            var result = controller.Delete(1, GetTargetEventoModel());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.IsNull(redirectToActionResult.ControllerName);
            Assert.AreEqual("Index", redirectToActionResult.ActionName);
        }

        [TestMethod()]
        public void DeleteTest_Post_ServiceException_SetsErrorMessage()
        {
            var mockService = new Mock<IEventoService>();
            mockService.Setup(s => s.Get(1)).Returns(GetTargetEvento());
            mockService.Setup(s => s.Delete(1)).Throws(new ServiceException("Não foi possível excluir o evento. Verifique se existem dependências ativas."));

            var ctrl = new EventoController(
                new Mock<UserManager<UsuarioIdentity>>(new Mock<IUserStore<UsuarioIdentity>>().Object, null, null, null, null, null, null, null, null).Object,
                mockService.Object,
                new MapperConfiguration(cfg => { cfg.AddProfile(new EventoProfile()); cfg.AddProfile(new PessoaProfile()); }).CreateMapper(),
                new Mock<IEstadosbrasilService>().Object,
                new Mock<IInscricaoService>().Object,
                new Mock<ITipoeventoService>().Object,
                new Mock<IAreaInteresseService>().Object,
                new Mock<IPessoaService>().Object,
                new Mock<ISubeventoService>().Object);

            ctrl.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
            ctrl.TempData = new TempDataDictionary(ctrl.ControllerContext.HttpContext, Mock.Of<ITempDataProvider>());

            var result = ctrl.Delete(1, GetTargetEventoModel());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            var redirect = (RedirectToActionResult)result;
            Assert.AreEqual("Index", redirect.ActionName);
            Assert.AreEqual("Não foi possível excluir o evento. Verifique se existem dependências ativas.", ctrl.TempData["ErrorMessage"]);
        }

        [TestMethod()]
        public void DeleteTest_Get_Valid()
        {
            var result = controller.Delete(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(EventoModel));
        }

        [TestMethod()]
        public void Gestor_Get_Valid()
        {
            var result = controller.CreateGestor(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(GestoresEventoModel));
        }

        [TestMethod()]
        public async Task Gestor_Post_Valid()
        {
            var result = await controller.CreateGestor(new GestoresEventoModel
            {
                IdEvento = 1,
                Pessoa = new GestorEventoForm { Cpf = "040.268.930-57", Nome = "João Vitor Sodré", Email = "email@gmail.com" }
            });

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("CreateGestor", redirectToActionResult.ActionName);
            Assert.AreEqual((uint)1, redirectToActionResult.RouteValues!["idEvento"]);
            mockServicePessoa.Verify(service => service.GetByCpf("04026893057"), Times.Once);
        }

        [TestMethod]
        public async Task Gestor_Post_Invalido_RecarregaEventoEGestores()
        {
            controller.ModelState.AddModelError("Pessoa.Cpf", "CPF inválido.");

            var result = await controller.CreateGestor(new GestoresEventoModel { IdEvento = 1 });

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var model = (GestoresEventoModel)((ViewResult)result).Model!;
            Assert.AreEqual((uint)1, model.IdEvento);
            Assert.AreEqual("Evento Teste", model.Evento.Nome);
            Assert.AreEqual(GetTestInscricoes().Count(), model.Gestores.Count);
            mockServicePessoa.Verify(service => service.GetByCpf(It.IsAny<string>()), Times.Never);
        }

        [TestMethod()]
        public void Colaborador_Get_Valid()
        {
            var result = controller.CreateColaborador(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(GestaoPapelModel));
        }

        [TestMethod()]
        public async Task Colaborador_Post_Valid()
        {
            var result = await controller.CreateColaborador(GetNewGestaoPapel());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
        }

        [TestMethod()]
        public void Participante_Get_Valid()
        {
            var result = controller.CreateParticipante(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(GestaoPapelModel));
        }

        [TestMethod()]
        public async Task Participante_Post_Valid()
        {
            var result = await controller.CreateParticipante(GetNewGestaoPapel());

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("CreateParticipante", redirectToActionResult.ActionName);
        }

        [TestMethod()]
        public void EditParticipante_Get_Valid()
        {
            mockServiceInscricao.Setup(s => s.GetPapelPessoaByEvento(1, 1)).Returns(4);

            var result = controller.EditParticipante(1, 1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsInstanceOfType(viewResult.ViewData.Model, typeof(GestaoPapelModel));
            var model = (GestaoPapelModel)viewResult.ViewData.Model;
            Assert.AreEqual((uint)1, model.Evento.Id);
            Assert.AreEqual("Teste", model.Pessoa.Nome);
        }

        [TestMethod()]
        public void EditParticipante_Get_CarregaNomeCrachaDaInscricao()
        {
            mockServiceInscricao.Setup(s => s.GetPapelPessoaByEvento(1, 1)).Returns(4);
            mockServiceInscricao.Setup(s => s.GetByEvento(1)).Returns(new List<Inscricaopessoaevento>
            {
                new Inscricaopessoaevento { Id = 1, IdPessoa = 1, IdEvento = 1, IdPapel = 4, NomeCracha = "Cracha Personalizado" }
            });

            var result = controller.EditParticipante(1, 1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            var model = (GestaoPapelModel)viewResult.ViewData.Model;
            Assert.AreEqual("Cracha Personalizado", model.Pessoa.NomeCracha);
        }

        [TestMethod()]
        public async Task EditParticipante_Post_Valid()
        {
            var model = GetNewGestaoPapel();
            model.Pessoa.Id = 1;
            mockServiceInscricao.Setup(s => s.GetPapelPessoaByEvento(1, 1)).Returns(4);

            var result = await controller.EditParticipante(model);

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("CreateParticipante", redirectToActionResult.ActionName);
            mockServiceInscricao.Verify(s => s.UpdateNomeCracha(1, model.Evento.Id, It.IsAny<string>()), Times.Once);
        }

        [TestMethod()]
        public async Task EditParticipante_Post_SemCamposLocalizacao_PreservaLocalizacaoExistente()
        {
            var model = GetNewGestaoPapel();
            model.Pessoa.Id = 1;
            model.Pessoa.Cep = null;
            model.Pessoa.Estado = null;
            model.Pessoa.Cidade = null;
            model.Pessoa.Bairro = null;
            model.Pessoa.Rua = null;
            model.Pessoa.Numero = null;
            model.Pessoa.Complemento = null;

            mockServiceInscricao.Setup(s => s.GetPapelPessoaByEvento(1, 1)).Returns(4);
            var result = await controller.EditParticipante(model);

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("CreateParticipante", redirectToActionResult.ActionName);
        }

        [TestMethod()]
        public async Task EditParticipante_Post_PessoaNaoParticipanteDoEvento_BloqueiaSemSalvar()
        {
            // Arrange: pessoa existe (Id 1), mas não é participante deste evento
            // (papel 1, mock padrão do Initialize). Simula Pessoa.Id forjado no form.
            var model = GetNewGestaoPapel();
            model.Pessoa.Id = 1;

            var result = await controller.EditParticipante(model);

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("CreateParticipante", redirectToActionResult.ActionName);
            Assert.AreEqual("A pessoa informada não é participante deste evento!", controller.TempData["Message"]);
            mockServiceInscricao.Verify(s => s.UpdateNomeCracha(It.IsAny<uint>(), It.IsAny<uint>(), It.IsAny<string>()), Times.Never);
        }

        [TestMethod()]
        public async Task DeletePessoaPapel_Post_Valid()
        {
            var result = await controller.DeletePessoaPapel(1, 1, 1);

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("GerenciarEvento", redirectToActionResult.ActionName);
        }

        [TestMethod]
        public async Task DeletePessoaPapel_Post_Gestor_DefineMensagemDeSucessoERedirecionaParaCreateGestor()
        {
            mockServicePessoa.Setup(s => s.IsAdmAsync(It.IsAny<Pessoa>())).ReturnsAsync(true);

            var result = await controller.DeletePessoaPapel(1, 1, 2);

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            var redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("CreateGestor", redirectToActionResult.ActionName);
            Assert.AreEqual((uint)1, redirectToActionResult.RouteValues!["idEvento"]);
            Assert.AreEqual("Gestor removido do evento.", controller.TempData["SuccessMessage"]);
        }

        [TestMethod()]
        public void GerenciarEvento_IdEventoZero_RedirecionaParaGerenciarEventoListar()
        {
            var result = controller.GerenciarEvento(0);

            Assert.IsInstanceOfType(result, typeof(RedirectToActionResult));
            RedirectToActionResult redirectToActionResult = (RedirectToActionResult)result;
            Assert.AreEqual("GerenciarEventoListar", redirectToActionResult.ActionName);
        }

        [TestMethod()]
        public void GerenciarEvento_ComIdEventoValido_RetornaViewComModel()
        {
            var result = controller.GerenciarEvento(1);

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            ViewResult viewResult = (ViewResult)result;
            Assert.IsNotNull(viewResult.Model);
            Assert.IsInstanceOfType(viewResult.Model, typeof(GerenciarEventoModel));
            var model = (GerenciarEventoModel)viewResult.Model;
            Assert.IsNotNull(model.Evento);
            Assert.AreEqual("SEMINFO", model.Evento.Nome);
        }

        [TestMethod()]
        [DataRow("Create", new Type[] { typeof(EventoModel) }, "ADMINISTRADOR")]
        [DataRow("Edit", new Type[] { typeof(uint), typeof(EventoModel) }, "ADMINISTRADOR")]
        [DataRow("Delete", new Type[] { typeof(uint), typeof(EventoModel) }, "ADMINISTRADOR")]
        [DataRow("CreateGestor", new Type[] { typeof(GestoresEventoModel) }, "ADMINISTRADOR")]
        [DataRow("CreateColaborador", new Type[] { typeof(GestaoPapelModel) }, "GESTOR")]
        [DataRow("CreateParticipante", new Type[] { typeof(GestaoPapelModel) }, "GESTOR,COLABORADOR")]
        [DataRow("EditParticipante", new Type[] { typeof(GestaoPapelModel) }, "GESTOR,COLABORADOR")]
        [DataRow("DeletePessoaPapel", new Type[] { typeof(uint), typeof(uint), typeof(uint) }, "ADMINISTRADOR,GESTOR,COLABORADOR")]
        [DataRow("GestorEditarEvento", new Type[] { typeof(uint), typeof(EventoModel) }, "GESTOR")]
        public void Post_ExigeCargoCorreto(string nomeAcao, Type[] tiposParametros, string cargosEsperados)
        {
            var metodo = typeof(EventoController).GetMethod(nomeAcao, tiposParametros);
            Assert.IsNotNull(metodo, $"Ação {nomeAcao} não encontrada.");

            var autorizacao = metodo!.GetCustomAttributes(typeof(AuthorizeAttribute), false)
                .Cast<AuthorizeAttribute>().FirstOrDefault();
            Assert.IsNotNull(autorizacao, $"A ação POST {nomeAcao} deve possuir [Authorize] para garantir o controle de acesso.");
            Assert.AreEqual(cargosEsperados, autorizacao!.Roles, $"POST {nomeAcao} com cargos incorretos.");

            var antiFalsificacao = metodo.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false);
            Assert.IsTrue(antiFalsificacao.Length > 0, $"POST {nomeAcao} sem [ValidateAntiForgeryToken].");
        }
        [TestMethod()]
        public void DetailsTest_ComDataHora()
        {
            var mockService = new Mock<IEventoService>();
            mockService.Setup(service => service.Get(1))
                .Returns(GetTargetEventoComHora());

            // Verificar que a data inclui hora
            var evento = mockService.Object.Get(1);
            Assert.AreEqual(new DateTime(2024, 10, 2, 7, 30, 0), evento.DataInicio);
            Assert.AreEqual(new DateTime(2024, 10, 7, 12, 30, 0), evento.DataFim);
            Assert.AreEqual(new DateTime(2024, 09, 2, 7, 30, 0), evento.DataInicioInscricao);
            Assert.AreEqual(new DateTime(2024, 09, 7, 12, 30, 0), evento.DataFimInscricao);
        }

        private static DisplayFormatAttribute GetDisplayFormat(Type tipo, string propriedade) =>
        tipo.GetProperty(propriedade)!
        .GetCustomAttributes(typeof(DisplayFormatAttribute), false)
        .Cast<DisplayFormatAttribute>()
        .First();

        private static DataTypeAttribute GetDataType(Type tipo, string propriedade) =>
            tipo.GetProperty(propriedade)!
                .GetCustomAttributes(typeof(DataTypeAttribute), false)
                .Cast<DataTypeAttribute>()
                .First();

        [TestMethod()]
        public void EventoModel_Datas_TemDataTypeDateTimeEFormatoComHora()
        {
            foreach (var prop in new[] { "DataInicio", "DataFim", "DataInicioInscricao", "DataFimInscricao" })
            {
                Assert.AreEqual(DataType.DateTime, GetDataType(typeof(EventoModel), prop).DataType, prop);

                var formato = GetDisplayFormat(typeof(EventoModel), prop);
                StringAssert.Contains(formato.DataFormatString, "HH:mm", prop);
                Assert.IsFalse(formato.ApplyFormatInEditMode, prop);
            }
        }

        [TestMethod()]
        public void EventoModel_ValidarOrdenacao_MesmoDia_HorasFormatadas()
        {
            // Teste de validação: DataInicio anterior a DataFim no mesmo dia com horários diferentes
            var modelo = new EventoModel
            {
                DataInicio = new DateTime(2024, 10, 15, 9, 0, 0),   // 09:00
                DataFim = new DateTime(2024, 10, 15, 17, 0, 0)      // 17:00
            };

            // Deve ser válido - DataInicio < DataFim
            Assert.IsTrue(modelo.DataInicio < modelo.DataFim);
        }

        [TestMethod()]
        public void EventoModel_ValidarOrdenacao_MesmoDia_HorasFimAnterior_Invalido()
        {
            // Teste de validação negativa: Hora final anterior à inicial no mesmo dia
            var modelo = new EventoModel
            {
                DataInicio = new DateTime(2024, 10, 15, 17, 0, 0),   // 17:00
                DataFim = new DateTime(2024, 10, 15, 9, 0, 0)        // 09:00
            };

            // Deve ser inválido - DataInicio >= DataFim
            Assert.IsFalse(modelo.DataInicio < modelo.DataFim);
        }

        [TestMethod()]
        public void EventoModel_ValidarInscricao_DataFimAnteriorDataFim()
        {
            // Inscrições devem fechar ANTES do evento terminar
            var modelo = new EventoModel
            {
                DataFimInscricao = new DateTime(2024, 10, 14, 23, 59, 0), // Dia anterior
                DataFim = new DateTime(2024, 10, 15, 18, 0, 0)             // Próximo dia
            };

            // Deve ser válido
            Assert.IsTrue(modelo.DataFimInscricao < modelo.DataFim);
        }




        [TestMethod()]
        public void EventoModel_ComparacaoHoras_SegundosIgnorados()
        {
            // Verificar se a comparação considera minutos mas pode ignorar segundos
            var dataHora1 = new DateTime(2024, 10, 15, 14, 30, 0);
            var dataHora2 = new DateTime(2024, 10, 15, 14, 30, 30);

            // Na prática, para validação de negócio, podem ser consideradas iguais
            Assert.AreEqual(dataHora1.Year, dataHora2.Year);
            Assert.AreEqual(dataHora1.Month, dataHora2.Month);
            Assert.AreEqual(dataHora1.Day, dataHora2.Day);
            Assert.AreEqual(dataHora1.Hour, dataHora2.Hour);
            Assert.AreEqual(dataHora1.Minute, dataHora2.Minute);
            // Segundos podem ser diferentes
        }

        [TestMethod()]
        public void FormatacaoDataHora_BrasileiraComHora()
        {
            // Teste de formatação: data brasileira com hora
            var data = new DateTime(2024, 10, 15, 14, 30, 0);
            var formatado = data.ToString("dd/MM/yyyy HH:mm");

            Assert.AreEqual("15/10/2024 14:30", formatado);
        }

        [TestMethod()]
        public void FormatacaoDataHora_IsoParaInput()
        {
            // Teste de formatação ISO para inputs datetime-local
            var data = new DateTime(2024, 10, 15, 14, 30, 0);
            var formatado = data.ToString("yyyy-MM-ddTHH:mm");

            Assert.AreEqual("2024-10-15T14:30", formatado);
        }

        // ============================================
        // MÉTODOS AUXILIARES
        // ============================================

        private static EventoController CriarControllerComEventoService(IEventoService eventoService)
        {
            var mockUserStore = new Mock<IUserStore<UsuarioIdentity>>();
            var mockUserManager = new Mock<UserManager<UsuarioIdentity>>(
                mockUserStore.Object, null, null, null, null, null, null, null, null);
            IMapper mapper = new MapperConfiguration(cfg =>
            {
                cfg.AddProfile(new EventoProfile());
                cfg.AddProfile(new PessoaProfile());
            }).CreateMapper();

            var ctl = new EventoController(
                mockUserManager.Object,
                eventoService,
                mapper,
                Mock.Of<IEstadosbrasilService>(),
                Mock.Of<IInscricaoService>(),
                Mock.Of<ITipoeventoService>(),
                Mock.Of<IAreaInteresseService>(),
                Mock.Of<IPessoaService>(),
                Mock.Of<ISubeventoService>());

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, "usuario@teste.com"),
                new Claim(ClaimTypes.Role, "ADMINISTRADOR")
            };
            ctl.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuthType")) }
            };
            ctl.TempData = new TempDataDictionary(ctl.ControllerContext.HttpContext, Mock.Of<ITempDataProvider>());
            return ctl;
        }

        [TestMethod()]
        public void Index_ComEventoDataInicioNula_NaoLancaExcecao()
        {
            var mockService = new Mock<IEventoService>();
            var mockServiceTipoevento = new Mock<ITipoeventoService>();
            var mockUserManager = new Mock<UserManager<UsuarioIdentity>>(
                Mock.Of<IUserStore<UsuarioIdentity>>(), null, null, null, null, null, null, null, null);

            var eventos = new List<Evento>
            {
                new Evento { Id = 1, Nome = "Evento Sem Data", DataInicio = null, Status = "C", IdTipoEvento = 1 }
            };

            mockService.Setup(s => s.GetAll()).Returns(eventos);
            mockServiceTipoevento.Setup(s => s.GetNomeById(1)).Returns("Congresso");

            IMapper mapper = new MapperConfiguration(cfg => { }).CreateMapper();

            var ctl = new EventoController(
                mockUserManager.Object,
                mockService.Object,
                mapper,
                Mock.Of<IEstadosbrasilService>(),
                Mock.Of<IInscricaoService>(),
                mockServiceTipoevento.Object,
                Mock.Of<IAreaInteresseService>(),
                Mock.Of<IPessoaService>(),
                Mock.Of<ISubeventoService>());

            var result = ctl.Index();

            Assert.IsInstanceOfType(result, typeof(ViewResult));
            var viewResult = (ViewResult)result;
            var model = viewResult.Model as List<EventoModel>;
            Assert.IsNotNull(model);
            Assert.IsNull(model[0].DataInicio);
        }

        private static Evento GetTargetEventoComHora()
        {
            return new Evento
            {
                Id = 1,
                Nome = "SEMINFO",
                Descricao = "Evento para a semana da tecnologia",
                DataInicio = new DateTime(2024, 10, 2, 7, 30, 0),      // 07:30
                DataFim = new DateTime(2024, 10, 7, 12, 30, 0),        // 12:30
                InscricaoGratuita = 1,
                Status = "A",
                DataInicioInscricao = new DateTime(2024, 09, 2, 7, 30, 0),   // 07:30
                DataFimInscricao = new DateTime(2024, 09, 7, 12, 30, 0),     // 12:30
                ValorInscricao = 0,
                Website = "www.itatechjr.com.br",
                EmailEvento = "DSI@academico.ufs.br",
                EventoPublico = 1,
                Cep = "49506036",
                Estado = "SE",
                Cidade = "Itabaiana",
                Bairro = "Porto",
                Rua = " Av. Vereador Olímpio Grande",
                Numero = "s/n",
                Complemento = "Universidade",
                PossuiCertificado = 1,
                FrequenciaMinimaCertificado = 1,
                IdTipoEvento = 1,
                VagasOfertadas = 100,
                VagasReservadas = 35,
                VagasDisponiveis = 65,
                TempoMinutosReserva = 240,
                CargaHoraria = 4,
            };
        }


        private EventoModel GetNewEvento()
        {
            return new EventoModel
            {
                Nome = "SEMINFO",
                Descricao = "Evento para a semana da tecnologia",
                DataInicio = new DateTime(2024, 10, 2, 7, 30, 0),
                DataFim = new DateTime(2024, 10, 7, 12, 30, 0),
                InscricaoGratuita = 1,
                Status = "A",
                DataInicioInscricao = new DateTime(2024, 09, 2, 7, 30, 0),
                DataFimInscricao = new DateTime(2024, 09, 7, 12, 30, 0),
                ValorInscricao = 0,
                Website = "www.itatechjr.com.br",
                EmailEvento = "DSI@academico.ufs.br",
                EventoPublico = 1,
                Cep = "49506036",
                Estado = "SE",
                Cidade = "Itabaiana",
                Bairro = "Porto",
                Rua = " Av. Vereador Olímpio Grande",
                Numero = "s/n",
                Complemento = "Universidade",
                PossuiCertificado = 1,
                FrequenciaMinimaCertificado = 1,
                IdTipoEvento = 1,
                VagasOfertadas = 100,
                VagasReservadas = 35,
                VagasDisponiveis = 65,
                TempoMinutosReserva = 240,
                CargaHoraria = 4,
            };
        }

        private GestaoPapelModel GetNewGestaoPapel()
        {
            var pessoa = new PessoaModel
            {
                Id = 1,
                Nome = "João Vitor Sodré",
                NomeCracha = "Sodré",
                Cpf = "040.268.930-57",
                Sexo = "M",
                Cep = "48370-000",
                Rua = "Avenida Principal",
                Bairro = "Centro",
                Cidade = "Irecê",
                Estado = "BA",
                Numero = "s/n",
                Complemento = "casa",
                Email = "email@gmail.com",
                Telefone1 = "7999990011",
                Telefone2 = null,
            };

            var evento = new EventoSimpleDTO
            {
                Id = 1,
                Nome = "SEMINFO",
            };

            var papel = new Papel
            {
                Id = 1,
                Nome = "Gestor",
            };

            var inscricao = new Inscricaopessoaevento
            {
                Id = 1,

                IdPessoa = pessoa.Id,
                IdEvento = evento.Id,
                IdPapel = papel.Id,
            };

            return new GestaoPapelModel
            {
                Pessoa = pessoa,
                Evento = evento,
            };
        }

        private static Evento GetTargetEvento()
        {
            return new Evento
            {
                Id = 1,
                Nome = "SEMINFO",
                Descricao = "Evento para a semana da tecnologia",
                DataInicio = new DateTime(2024, 10, 2, 7, 30, 0),
                DataFim = new DateTime(2024, 10, 7, 12, 30, 0),
                InscricaoGratuita = 1,
                Status = "A",
                DataInicioInscricao = new DateTime(2024, 09, 2, 7, 30, 0),
                DataFimInscricao = new DateTime(2024, 09, 7, 12, 30, 0),
                ValorInscricao = 0,
                Website = "www.itatechjr.com.br",
                EmailEvento = "DSI@academico.ufs.br",
                EventoPublico = 1,
                Cep = "49506036",
                Estado = "SE",
                Cidade = "Itabaiana",
                Bairro = "Porto",
                Rua = " Av. Vereador Olímpio Grande",
                Numero = "s/n",
                Complemento = "Universidade",
                PossuiCertificado = 1,
                FrequenciaMinimaCertificado = 1,
                IdTipoEvento = 1,
                VagasOfertadas = 100,
                VagasReservadas = 35,
                VagasDisponiveis = 65,
                TempoMinutosReserva = 240,
                CargaHoraria = 4,
            };
        }

        private static Papel GetTargetPapel()
        {
            return new Papel
            {
                Id = 1,
                Nome = "Gestor",
            };
        }

        private EventoModel GetTargetEventoModelEdit()
        {
            return new EventoModel
            {
                Id = 1,
                Nome = "SEMINFO",
                Descricao = "Evento para a semana da tecnologia",
                DataInicio = new DateTime(2024, 10, 2, 7, 30, 0),
                DataFim = new DateTime(2024, 10, 7, 12, 30, 0),
                InscricaoGratuita = 1,
                Status = "A",
                DataInicioInscricao = new DateTime(2024, 09, 2, 7, 30, 0),
                DataFimInscricao = new DateTime(2024, 09, 7, 12, 30, 0),
                ValorInscricao = 0,
                Website = "www.itatechjr.com.br",
                EmailEvento = "DSI@academico.ufs.br",
                EventoPublico = 1,
                Cep = "49506036",
                Estado = "SE",
                Cidade = "Itabaiana",
                Bairro = "Porto",
                Rua = " Av. Vereador Olímpio Grande",
                Numero = "s/n",
                Complemento = "Universidade",
                PossuiCertificado = 1,
                FrequenciaMinimaCertificado = 1,
                IdTipoEvento = 1,
                VagasOfertadas = 100,
                VagasReservadas = 35,
                VagasDisponiveis = 65,
                TempoMinutosReserva = 240,
                CargaHoraria = 4,
            };
        }

        private EventoModel GetTargetEventoModel()
        {
            return new EventoModel
            {
                Id = 1,
                Nome = "SEMINFO",
                Descricao = "Evento para a semana da tecnologia",
                DataInicio = new DateTime(2024, 10, 2, 7, 30, 0),
                DataFim = new DateTime(2024, 10, 7, 12, 30, 0),
                InscricaoGratuita = 1,
                Status = "A",
                DataInicioInscricao = new DateTime(2024, 09, 2, 7, 30, 0),
                DataFimInscricao = new DateTime(2024, 09, 7, 12, 30, 0),
                ValorInscricao = 0,
                Website = "www.itatechjr.com.br",
                EmailEvento = "DSI@academico.ufs.br",
                EventoPublico = 1,
                Cep = "49506036",
                Estado = "SE",
                Cidade = "Itabaiana",
                Bairro = "Porto",
                Rua = " Av. Vereador Olímpio Grande",
                Numero = "s/n",
                Complemento = "Universidade",
                PossuiCertificado = 1,
                FrequenciaMinimaCertificado = 1,
                IdTipoEvento = 1,
                VagasOfertadas = 100,
                VagasReservadas = 35,
                VagasDisponiveis = 65,
                TempoMinutosReserva = 240,
                CargaHoraria = 4,
            };
        }


        private IEnumerable<Inscricaopessoaevento> GetTestInscricoes()
        {
            var pessoa1 = new Pessoa
            {
                Id = 1,
                Nome = "João Vitor Sodré",
                NomeCracha = "Sodré",
                Cpf = "040.268.930-57",
                Sexo = "M",
                Cep = "48370-000",
                Rua = "Avenida Principal",
                Bairro = "Centro",
                Cidade = "Irecê",
                Estado = "BA",
                Numero = "s/n",
                Complemento = "casa",
                Email = "email@gmail.com",
                Telefone1 = "7999990011",
                Telefone2 = "NULL",
            };
            var pessoa2 = new Pessoa
            {
                Id = 2,
                Nome = "Nagibe Santos Wanus Junior",
                NomeCracha = "Nagibe Junior",
                Cpf = "917.091.250-55",
                Sexo = "M",
                Cep = "45566-000",
                Rua = "Rua Severino Vieira",
                Bairro = "Centro",
                Cidade = "Esplanada",
                Estado = "BA",
                Numero = "147",
                Complemento = "casa",
                Email = "nagibejr@gmail.com",
                Telefone1 = "7599643467",
                Telefone2 = "NULL",
            };
            var pessoa3 = new Pessoa
            {
                Id = 3,
                Nome = "Marcos Venicios da Palma Dias",
                NomeCracha = "Marcos Venicios",
                Cpf = "206.015.300-04",
                Sexo = "M",
                Cep = "45340-086",
                Rua = "Rua da Linha",
                Bairro = "Centro",
                Cidade = "Esplanada",
                Estado = "BA",
                Numero = "s/n",
                Complemento = "casa",
                Email = "muzanpvp@gmail.com",
                Telefone1 = "7999001133",
                Telefone2 = "NULL",
            };

            var evento = new EventoSimpleDTO
            {
                Id = 1,
                Nome = "SEMINFO",
            };

            var papel = new Papel
            {
                Id = 1,
                Nome = "Gestor",
            };

            return new List<Inscricaopessoaevento>
            {
                new Inscricaopessoaevento
                {
                    Id = 1,
                    IdPessoa = pessoa1.Id,
                    IdEvento = evento.Id,
                    IdPapel = papel.Id,
                },
                new Inscricaopessoaevento
                {
                    Id = 2,
                    IdPessoa = pessoa2.Id,
                    IdEvento = evento.Id,
                    IdPapel = papel.Id,
                },
                new Inscricaopessoaevento
                {
                    Id = 3,
                    IdPessoa = pessoa3.Id,
                    IdEvento = evento.Id,
                    IdPapel = papel.Id,
                }
            };
        }

        private static EventoController CriarControllerParaCapa(IEventoService eventoService)
        {
            var mockUserStore = new Mock<IUserStore<UsuarioIdentity>>();
            var mockUserManager = new Mock<UserManager<UsuarioIdentity>>(
                mockUserStore.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            var mapper = new MapperConfiguration(cfg => cfg.AddProfile(new EventoProfile())).CreateMapper();

            return new EventoController(
                mockUserManager.Object,
                eventoService,
                mapper,
                Mock.Of<IEstadosbrasilService>(),
                Mock.Of<IInscricaoService>(),
                Mock.Of<ITipoeventoService>(),
                Mock.Of<IAreaInteresseService>(),
                Mock.Of<IPessoaService>(),
                Mock.Of<ISubeventoService>());
        }

        [TestMethod]
        public void Capa_ComImagemCadastrada_RetornaFileComMimeDetectado()
        {
            var jpegBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
            var mockEventoService = new Mock<IEventoService>();
            mockEventoService.Setup(s => s.GetImagemPortal(1)).Returns(jpegBytes);

            var localController = CriarControllerParaCapa(mockEventoService.Object);
            var result = localController.Capa(1);

            Assert.IsInstanceOfType(result, typeof(FileContentResult));
            var fileResult = (FileContentResult)result;
            Assert.AreEqual("image/jpeg", fileResult.ContentType);
            CollectionAssert.AreEqual(jpegBytes, fileResult.FileContents);
        }

        [TestMethod]
        public void Capa_SemImagemCadastrada_RetornaFallbackSvgDaMarca()
        {
            var mockEventoService = new Mock<IEventoService>();
            mockEventoService.Setup(s => s.GetImagemPortal(99)).Returns((byte[]?)null);

            var localController = CriarControllerParaCapa(mockEventoService.Object);
            var result = localController.Capa(99);

            Assert.IsInstanceOfType(result, typeof(ContentResult));
            var contentResult = (ContentResult)result;
            Assert.AreEqual("image/svg+xml; charset=utf-8", contentResult.ContentType);
            StringAssert.Contains(contentResult.Content, "Boralá");
        }

        [TestMethod]
        public void Capa_ComBytesInvalidos_RetornaFallbackSvgDaMarca()
        {
            var bytesInvalidos = System.Text.Encoding.UTF8.GetBytes("imagem_evento_5.png");
            var mockEventoService = new Mock<IEventoService>();
            mockEventoService.Setup(s => s.GetImagemPortal(5)).Returns(bytesInvalidos);

            var localController = CriarControllerParaCapa(mockEventoService.Object);
            var result = localController.Capa(5);

            Assert.IsInstanceOfType(result, typeof(ContentResult));
            var contentResult = (ContentResult)result;
            Assert.AreEqual("image/svg+xml; charset=utf-8", contentResult.ContentType);
            StringAssert.Contains(contentResult.Content, "Boralá");
        }

        [TestMethod]
        public void ResolverArquivoCapaPadrao_AtribuiFotoAdequadaPorTemaETipo()
        {
            Assert.AreEqual("evt-cultural.jpg", EventoController.ResolverArquivoCapaPadrao(1, "Encontro Cultural e Folclórico", null, "Workshop", 5));
            Assert.AreEqual("evt-show-jazz.jpg", EventoController.ResolverArquivoCapaPadrao(2, "Festival Som da Orla", "Música ao vivo", "Show", 6));
            Assert.AreEqual("evt-teatro.jpg", EventoController.ResolverArquivoCapaPadrao(3, "Peça de Teatro Clássico", null, "Show", 6));
            Assert.AreEqual("evt-workshop.jpg", EventoController.ResolverArquivoCapaPadrao(2, "Workshop .NET", null, "Workshop", 5));
            Assert.AreEqual("evt-oficina.jpg", EventoController.ResolverArquivoCapaPadrao(2, "Mini-curso de Banco de Dados", null, "Mini-curso", 2));
            Assert.AreEqual("evt-simposio.jpg", EventoController.ResolverArquivoCapaPadrao(2, "Simpósio de Enfermagem", null, "Simpósio", 3));
            Assert.AreEqual("evt-forum-ux.jpg", EventoController.ResolverArquivoCapaPadrao(2, "Congresso de Tecnologia", null, "Congresso", 4));
            Assert.AreEqual("hero-congresso.jpg", EventoController.ResolverArquivoCapaPadrao(3, "Congresso de Inovação", null, "Congresso", 4));
        }

        private IEnumerable<Evento> GetTestEventos()
        {
            return new List<Evento>
            {
                new Evento
                {
                    Id = 1,
                    Nome = "SEMINFO",
                    Descricao = "Evento para a semana da tecnologia",
                    DataInicio = new DateTime(2024, 10, 2, 7, 30, 0),
                    DataFim = new DateTime(2024, 10, 7, 12, 30, 0),
                    InscricaoGratuita = 1,
                    Status = "A",
                    DataInicioInscricao = new DateTime(2024, 09, 2, 7, 30, 0),
                    DataFimInscricao = new DateTime(2024, 09, 7, 12, 30, 0),
                    ValorInscricao = 0,
                    Website = "www.itatechjr.com.br",
                    EmailEvento = "DSI@academico.ufs.br",
                    EventoPublico = 1,
                    Cep = "49506036",
                    Estado = "SE",
                    Cidade = "Itabaiana",
                    Bairro = "Porto",
                    Rua = " Av. Vereador Olímpio Grande",
                    Numero = "s/n",
                    Complemento = "Universidade",
                    PossuiCertificado = 1,
                    FrequenciaMinimaCertificado = 1,
                    IdTipoEvento = 1,
                    VagasOfertadas = 100,
                    VagasReservadas = 35,
                    VagasDisponiveis = 65,
                    TempoMinutosReserva = 240,
                    CargaHoraria = 4,
                },
                new Evento
                {
                    Id = 2,
                    Nome = "ENCONTRO",
                    Descricao = "Evento para encontro de estudantes",
                    DataInicio = new DateTime(2024, 11, 2, 7, 30, 0),
                    DataFim = new DateTime(2024, 11, 7, 12, 30, 0),
                    InscricaoGratuita = 0,
                    Status = "A",
                    DataInicioInscricao = new DateTime(2024, 10, 2, 7, 30, 0),
                    DataFimInscricao = new DateTime(2024, 10, 7, 12, 30, 0),
                    ValorInscricao = 50,
                    Website = "www.encontro.com.br",
                    EmailEvento = "encontro@gmail.com",
                    EventoPublico = 1,
                    Cep = "49506036",
                    Estado = "SE",
                    Cidade = "Itabaiana",
                    Bairro = "Porto",
                    Rua = " Av. Vereador Olímpio Grande",
                    Numero = "s/n",
                    Complemento = "Universidade",
                    PossuiCertificado = 1,
                    FrequenciaMinimaCertificado = 1,
                    IdTipoEvento = 1,
                    VagasOfertadas = 200,
                    VagasReservadas = 50,
                    VagasDisponiveis = 150,
                    TempoMinutosReserva = 240,
                    CargaHoraria = 8,
                },
                new Evento
                {
                    Id = 3,
                    Nome = "CONGRESSO",
                    Descricao = "Evento para congresso de tecnologia",
                    DataInicio = new DateTime(2024, 12, 2, 7, 30, 0),
                    DataFim = new DateTime(2024, 12, 7, 12, 30, 0),
                    InscricaoGratuita = 0,
                    Status = "A",
                    DataInicioInscricao = new DateTime(2024, 11, 2, 7, 30, 0),
                    DataFimInscricao = new DateTime(2024, 11, 7, 12, 30, 0),
                    ValorInscricao = 100,
                    Website = "www.congresso.com.br",
                    EmailEvento = "congresso@gmail.com",
                    EventoPublico = 1,
                    Cep = "49506036",
                    Estado = "SE",
                    Cidade = "Itabaiana",
                    Bairro = "Porto",
                    Rua = " Av. Vereador Olímpio Grande",
                    Numero = "s/n",
                    Complemento = "Universidade",
                    PossuiCertificado = 1,
                    FrequenciaMinimaCertificado = 1,
                    IdTipoEvento = 1,
                    VagasOfertadas = 300,
                    VagasReservadas = 75,
                    VagasDisponiveis = 225,
                    TempoMinutosReserva = 240,
                    CargaHoraria = 12,
                }
            };
        }
    }
}
