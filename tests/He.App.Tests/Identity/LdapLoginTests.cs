using System.Runtime.Versioning;
using He.App.Identity;
using Xunit;

[SupportedOSPlatform("windows")]
public class LdapLoginTests
{
    [Theory]
    [InlineData("edu", "edu")]
    [InlineData(@"CHS\edu", "edu")]
    [InlineData("edu@chs.local", "edu")]
    public void Normaliza_usuario(string entrada, string esperado)
        => Assert.Equal(esperado, LdapLoginService.SamDe(entrada));

    [Theory]
    [InlineData("CN=Auditores_HE,OU=Grupos,DC=chs,DC=local", "Auditores_HE", true)]
    [InlineData("CN=Auditores_HE", "Auditores_HE", true)]
    [InlineData("CN=auditores_he,OU=Grupos,DC=chs,DC=local", "Auditores_HE", true)]
    [InlineData("CN=Auditores_HE_extra,OU=Grupos,DC=chs,DC=local", "Auditores_HE", false)]
    [InlineData("CN=Grupos,OU=Auditores_HE,DC=chs,DC=local", "Auditores_HE", false)]
    [InlineData("CN=Auditores_HE,OU=Grupos,DC=chs,DC=local", "Auditores", false)]
    public void EhMembro_casa_cn_exata_no_dn(string dn, string grupo, bool esperado)
        => Assert.Equal(esperado, LdapLoginService.EhMembro(dn, grupo));
}
