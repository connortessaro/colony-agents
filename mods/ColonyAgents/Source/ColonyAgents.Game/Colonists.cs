using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class Colonists
    {
        public static Pawn? Named(List<Pawn> colonists, string name)
        {
            return colonists.FirstOrDefault(each => NameMatching.Same(name, each.Name.ToStringShort));
        }

        public static Refused NoneNamed(List<Pawn> colonists, string name)
        {
            return new Refused("there is no colonist named " + name + ". Colonists: " + string.Join(", ", colonists.Select(each => each.Name.ToStringShort)));
        }
    }
}
