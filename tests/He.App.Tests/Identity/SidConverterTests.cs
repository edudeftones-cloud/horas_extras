using He.App.Identity;
using Xunit;

public class SidConverterTests
{
    [Fact]
    public void Converte_local_system()
    {
        // S-1-5-18 (Local System): rev=1, count=1, authority=5, sub=18 (LE)
        byte[] sid = { 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x05, 0x12, 0x00, 0x00, 0x00 };
        Assert.Equal("S-1-5-18", SidConverter.SddlDeSid(sid));
    }

    [Fact]
    public void Converte_domain_sid_com_rid()
    {
        // S-1-5-21-1004336348-1177238915-682003330-512 (Domain Admins):
        // rev=1, count=5, authority=[0,0,0,0,0,5], sub-authorities LE:
        //   21, 1004336348, 1177238915, 682003330, 512
        byte[] sid =
        {
            0x01, 0x05,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x05,
            0x15, 0x00, 0x00, 0x00,       // 21
            0xdc, 0xf4, 0xdc, 0x3b,       // 1004336348
            0x83, 0x3d, 0x2b, 0x46,       // 1177238915
            0x82, 0x8b, 0xa6, 0x28,       // 682003330
            0x00, 0x02, 0x00, 0x00        // 512
        };
        Assert.Equal("S-1-5-21-1004336348-1177238915-682003330-512",
            SidConverter.SddlDeSid(sid));
    }

    [Fact]
    public void Rejeita_sid_curto()
    {
        Assert.Throws<ArgumentException>(() => SidConverter.SddlDeSid(new byte[] { 0x01 }));
    }
}
