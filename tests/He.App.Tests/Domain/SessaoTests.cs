using System.Collections.Generic;
using He.App.Domain;
using Xunit;

public class SessaoTests
{
    private static System.DateTime T(int h, int m) => new(2026, 9, 1, h, m, 0, System.DateTimeKind.Utc);

    [Fact]
    public void Eventos_dentro_do_gap_formam_uma_sessao()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(9,0) },
            new() { Sam="u", Tipo="heartbeat", Utc=T(9,1) },
            new() { Sam="u", Tipo="tab", Utc=T(9,15) },
        };
        var s = Sessao.Montar(ev);
        Assert.Single(s);
        Assert.Equal(3, s[0].Eventos);
        Assert.True(s[0].Minutos >= 15 && s[0].Minutos < 16);
    }

    [Fact]
    public void Gap_maior_que_20min_separa_sessao()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(9,0) },
            new() { Sam="u", Tipo="tab", Utc=T(10,0) },
        };
        Assert.Equal(2, Sessao.Montar(ev).Count);
    }

    [Fact]
    public void Apenas_open_sem_interacao_nao_conta_como_acessou()
    {
        var ev = new List<EventoLinha> { new() { Sam="u", Tipo="open", Utc=T(9,0) } };
        Assert.False(Sessao.Acessou(Sessao.Montar(ev)));
    }

    [Fact]
    public void Open_com_heartbeat_conta_como_acessou()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=T(9,0) },
            new() { Sam="u", Tipo="heartbeat", Utc=T(9,1) },
        };
        Assert.True(Sessao.Acessou(Sessao.Montar(ev)));
    }

    [Fact]
    public void Sessao_cruzando_meia_noite_nao_quebra()
    {
        var ev = new List<EventoLinha> {
            new() { Sam="u", Tipo="open", Utc=new System.DateTime(2026,9,1,23,50,0,System.DateTimeKind.Utc) },
            new() { Sam="u", Tipo="tab", Utc=new System.DateTime(2026,9,2,0,5,0,System.DateTimeKind.Utc) },
        };
        Assert.Single(Sessao.Montar(ev));
    }

    [Fact]
    public void Duracao_limita_ao_cap_de_4h()
    {
        var ev = new List<EventoLinha> { new() { Sam="u", Tipo="open", Utc=T(8,0) } };
        for (int m = 15; m <= 270; m += 15)
            ev.Add(new() { Sam="u", Tipo="heartbeat", Utc=T(8,0).AddMinutes(m) });
        var s = Sessao.Montar(ev);
        Assert.Single(s);
        Assert.True(s[0].Minutos <= 240);
        Assert.True(s[0].Eventos > 1);
    }
}
