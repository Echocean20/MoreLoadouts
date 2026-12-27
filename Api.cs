namespace MoreLoadouts
{
    /// <summary>For Split Pylons, which finds these by name, so changing one here means changing it there.</summary>
    public static class Api
    {
        /// <summary>Whether this mod is in use in the current game. On a server that goes for every player.</summary>
        public static bool InUse => Library.Offered;

        /// <summary>Whether the menu greys out weapons that would go through one on a nearby pylon.</summary>
        public static bool ChecksRoom => Library.Offered && MeshReader.Possible && Plugin.BlockTouching.Value;
    }
}
