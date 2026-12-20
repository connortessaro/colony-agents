using System;
using System.IO;
using Verse;

namespace ColonyAgents.Game
{
    public static class MindsLog
    {
        public static string FilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents", "data", "minds.jsonl");
        }

        public static void Write(string line)
        {
            try
            {
                string path = FilePath();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(path, line + "\n");
            }
            catch (Exception error)
            {
                Log.Message("[ColonyAgents] cannot write the minds log: " + error.Message);
            }
        }
    }
}
