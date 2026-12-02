namespace AgentBridge.Core
{
    public static class RefusalCode
    {
        public const string UnknownArgument = "unknown_argument";
        public const string MissingArgument = "missing_argument";
        public const string WrongType = "wrong_type";
        public const string NotInList = "not_in_list";
        public const string OutOfRange = "out_of_range";
        public const string NotFound = "not_found";
        public const string NoGame = "no_game";
        public const string NotNow = "not_now";
        public const string GameBusy = "game_busy";
        public const string InternalError = "internal_error";
        public const string SaveNotWritten = "save_not_written";
    }

    public sealed class Refusal
    {
        public Refusal(string code, string message, string hint, Json? facts = null)
        {
            Code = code;
            Message = message;
            Hint = hint;
            Facts = facts;
        }

        public string Code { get; }

        public string Message { get; }

        public string Hint { get; }

        public Json? Facts { get; }

        public Json ToJson()
        {
            return Json.Object(
                ("code", Code),
                ("message", Message),
                ("hint", Hint),
                ("nothingChanged", true));
        }
    }
}
