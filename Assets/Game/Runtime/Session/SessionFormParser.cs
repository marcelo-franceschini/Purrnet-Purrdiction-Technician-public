using System.Globalization;

namespace CapsuleGame
{
    /// <summary>Validation of the text a player types in the Host and Join forms.</summary>
    public static class SessionFormParser
    {
        public static bool TryParsePort(string text, out ushort port, out string error)
        {
            if (!ushort.TryParse(text != null ? text.Trim() : "", NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port == 0)
            {
                error = "Porta UDP invalida. Informe um numero de 1 a 65535 (padrao: 5000).";
                return false;
            }
            error = "";
            return true;
        }

        public static bool TryParseMaxPlayers(string text, out int maxPlayers, out string error)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxPlayers) ||
                maxPlayers < 1 || maxPlayers > ControllerContract.MaxPlayers)
            {
                error = $"Limite de jogadores invalido. Informe entre 1 e {ControllerContract.MaxPlayers}.";
                return false;
            }
            error = "";
            return true;
        }
    }
}
