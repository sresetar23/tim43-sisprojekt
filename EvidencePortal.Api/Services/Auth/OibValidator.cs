namespace EvidencePortal.Api.Services.Auth;

public static class OibValidator
{
    public static bool IsValid(string? oib)
    {
        if (oib is not { Length: 11 } || !oib.All(char.IsAsciiDigit)) return false;

        var a = 10;
        for (var i = 0; i < 10; i++)
        {
            a = (a + (oib[i] - '0')) % 10;
            if (a == 0) a = 10;
            a = a * 2 % 11;
        }

        var check = 11 - a;
        if (check == 10) check = 0;
        return check == oib[10] - '0';
    }
}
