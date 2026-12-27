using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using Mirage;
using Mirage.Authentication;
using Mirage.Serialization;
using NuclearOption.Networking;
using NuclearOption.Networking.Authentication;
using UnityEngine;

namespace MoreLoadouts
{
    /// <summary>Server to a player who is joining. Players without this mod ignore it.</summary>
    public struct Hello
    {
        public int protocol;
    }

    /// <summary>A joining player with this mod answering the server.</summary>
    public struct Answer
    {
        public int protocol;
    }

    /// <summary>
    /// The server only accepts weapons that are on its own lists, so the added ones need everyone in a multiplayer game to
    /// have this mod. A server with it turns away players without it while they are joining, and tells them why.
    /// The server always speaks first: a server without the mod counts messages it doesn't know against the player
    /// who sent them, and would eventually kick them.
    /// </summary>
    public static class Multiplayer
    {
        public const int Protocol = 8;

        // The player isn't loading anything yet at this point, so an answer only takes as long as the connection does.
        private const float AnswerTime = 6f;

        private static readonly Dictionary<INetworkPlayer, int> Answers = new Dictionary<INetworkPlayer, int>();
        private static NetworkManagerNuclearOption network;
        private static bool serverHasMod;

        private static bool joining;

        /// <summary>False only while in a multiplayer game whose server doesn't have this mod.</summary>
        internal static bool Allowed => !joining || serverHasMod;

        public static void Attach(NetworkManagerNuclearOption manager)
        {
            Writer<Hello>.Write = (writer, message) => writer.WritePackedInt32(message.protocol);
            Reader<Hello>.Read = reader => new Hello { protocol = reader.ReadPackedInt32() };
            Writer<Answer>.Write = (writer, message) => writer.WritePackedInt32(message.protocol);
            Reader<Answer>.Read = reader => new Answer { protocol = reader.ReadPackedInt32() };

            network = manager;
            network.Server.Started.AddListener(() =>
            {
                Answers.Clear();
                network.Server.MessageHandler.RegisterHandler<Answer>((player, answer) => Answers[player] = answer.protocol, true);
            });
            network.Server.Disconnected.AddListener(player => Answers.Remove(player));
            network.Client.Started.AddListener(() =>
            {
                serverHasMod = false;
                joining = !network.Server.Active;
                Library.Offer(Allowed);
                network.Client.MessageHandler.RegisterHandler<Hello>((server, hello) =>
                {
                    serverHasMod = hello.protocol == Protocol;
                    Library.Offer(Allowed);
                    server.Send(new Answer { protocol = Protocol });
                }, true);
            });
            network.Client.Disconnected.AddListener(_ =>
            {
                serverHasMod = joining = false;
                Library.Offer(Allowed);
            });
        }

        /// <summary>Runs on the server once the game itself is happy to let a player in.</summary>
        public static async UniTask<AuthenticationResult> Check(UniTask<AuthenticationResult> game, INetworkPlayer player, CancellationToken cancel)
        {
            AuthenticationResult result = await game;
            if (!result.Success || player.IsHost)
                return result;

            player.Send(new Hello { protocol = Protocol });
            int protocol;
            float giveUp = Time.unscaledTime + AnswerTime;
            while (!Answers.TryGetValue(player, out protocol))
            {
                if (cancel.IsCancellationRequested || !player.IsConnected)
                    return AuthenticationResult.CreateFail("Left before the More Loadouts check finished");
                if (Time.unscaledTime > giveUp)
                    return await Refuse(player, "This server requires the More Loadouts mod.");
                await UniTask.Yield();
            }
            return protocol == Protocol
                ? result
                : await Refuse(player, "Your version of the More Loadouts mod doesn't match this server's.");
        }

        private static async UniTask<AuthenticationResult> Refuse(INetworkPlayer player, string reason)
        {
            // The game's own message for this, so it is shown properly whether or not the player has any mods.
            player.Send(new NetworkAuthenticatorNuclearOption.AuthFailReason { Reason = reason });
            await UniTask.Delay(500, ignoreTimeScale: true);
            return AuthenticationResult.CreateFail(reason);
        }
    }

    [HarmonyPatch(typeof(NetworkManagerNuclearOption), nameof(NetworkManagerNuclearOption.Awake))]
    internal static class NetworkAwakePatch
    {
        private static void Postfix(NetworkManagerNuclearOption __instance) => Multiplayer.Attach(__instance);
    }

    [HarmonyPatch(typeof(NetworkAuthenticatorNuclearOption), "AuthenticateAsync")]
    internal static class AuthenticatePatch
    {
        private static void Postfix(INetworkPlayer player, CancellationToken cancellationToken, ref UniTask<AuthenticationResult> __result) =>
            __result = Multiplayer.Check(__result, player, cancellationToken);
    }
}