namespace EventoWeb.Models
{
    public class EventoCardViewModel
    {
        public EventoModel Evento { get; set; } = null!;
        public bool IsRail { get; set; }
        public bool IsGerenciado { get; set; }
    }
}
