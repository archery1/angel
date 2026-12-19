using System.Collections.Generic;
using System.Linq;
using ARStrike.Core;
using ARStrike.Match;
using Unity.Netcode;
using UnityEngine;

namespace ARStrike.Networking
{
    /// <summary>
    /// Server-owned coordinator for one Core Breach match.
    /// This component must live on a scene NetworkObject and only runs match decisions on the server.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class ARStrikeNetworkMatchController : NetworkBehaviour
    {
        private readonly NetworkVariable<byte> networkPhase =
            new NetworkVariable<byte>((byte)MatchPhase.WaitingForPlayers, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> networkRound =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> blueScore =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> redScore =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> connectedPlayerCount =
            new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> lobbyCountdown =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> phaseTime =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> objectivePhase =
            new NetworkVariable<byte>((byte)CoreObjectivePhase.Inactive, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> objectiveTime =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> objectiveProgress =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> activeSite =
            new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [SerializeField, Min(1f)] private float lobbyReadyCountdownSeconds = 12f;
        private readonly List<ARStrikeNetworkPlayer> players = new List<ARStrikeNetworkPlayer>();
        private CoreBreachMatchState matchState;
        private bool matchStarted;
        private bool matchRoomCloseRequested;
        private int lastPreparedRound;
        private ulong plantOwnerClientId;
        private ulong disarmOwnerClientId;
        private int plantDamageSequence;
        private int disarmDamageSequence;

        public static ARStrikeNetworkMatchController Instance { get; private set; }

        public MatchPhase CurrentPhase { get { return (MatchPhase)networkPhase.Value; } }
        public int CurrentRound { get { return networkRound.Value; } }
        public int BlueRounds { get { return blueScore.Value; } }
        public int RedRounds { get { return redScore.Value; } }
        public int ConnectedPlayerCount { get { return connectedPlayerCount.Value; } }
        public float LobbyCountdown { get { return lobbyCountdown.Value; } }
        public float PhaseTimeRemaining { get { return phaseTime.Value; } }
        public CoreObjectivePhase ObjectivePhase { get { return (CoreObjectivePhase)objectivePhase.Value; } }
        public float ObjectiveTimeRemaining { get { return objectiveTime.Value; } }
        public float ObjectiveProgress { get { return objectiveProgress.Value; } }
        public byte ActiveSiteIndex { get { return activeSite.Value; } }

        internal bool ServerAllowsMovement
        {
            get { return IsServer && matchStarted && matchState != null && matchState.Phase == MatchPhase.LiveRound; }
        }

        internal bool ServerAllowsCombat
        {
            get { return ServerAllowsMovement; }
        }

        internal bool ServerAllowsLoadoutChanges
        {
            get { return IsServer && matchStarted && matchState != null && matchState.Phase == MatchPhase.LoadoutPhase; }
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;

            if (IsServer)
            {
                matchState = new CoreBreachMatchState();
                SetNetworkPhase(MatchPhase.WaitingForPlayers);
                ResetNetworkScores();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!IsServer)
                return;

            DiscoverSpawnedPlayers();
            RemoveInvalidPlayers();
            connectedPlayerCount.Value = players.Count;

            if (!matchStarted)
            {
                TickLobby();
                SyncNetworkState();
                return;
            }

            if (matchState == null)
            {
                SyncNetworkState();
                return;
            }

            if (matchState.Phase == MatchPhase.MatchOver)
            {
                if (!matchRoomCloseRequested)
                {
                    matchRoomCloseRequested = true;
                    NetworkManager manager = NetworkManager.Singleton;
                    ARStrikeNetworkBootstrap bootstrap = manager != null
                        ? manager.GetComponent<ARStrikeNetworkBootstrap>()
                        : null;
                    if (bootstrap != null && bootstrap.IsAuthenticatedDedicatedServer)
                        bootstrap.CloseMatchRoom();
                }

                SyncNetworkState();
                return;
            }

            int blueAlive;
            int redAlive;
            CountAlivePlayers(out blueAlive, out redAlive);

            if (matchState.Phase == MatchPhase.LiveRound)
                matchState.TryResolveElimination(blueAlive, redAlive);

            if (matchState.Phase == MatchPhase.LiveRound)
            {
                bool plantValid = EvaluatePlantConditions();
                bool disarmValid = EvaluateDisarmConditions();
                matchState.Tick(Time.deltaTime, plantValid, disarmValid);
            }
            else
            {
                matchState.Tick(Time.deltaTime, false, false);
            }

            if (matchState.RoundNumber != lastPreparedRound)
                PrepareRound(matchState.RoundNumber);

            if (matchState.Objective.Phase != CoreObjectivePhase.Planting)
                plantOwnerClientId = 0;
            if (matchState.Objective.Phase != CoreObjectivePhase.Disarming)
                disarmOwnerClientId = 0;

            SyncNetworkState();
        }

        internal void RegisterPlayer(ARStrikeNetworkPlayer player)
        {
            if (!IsServer || player == null || players.Contains(player))
                return;

            if (matchStarted)
            {
                NetworkManager.Singleton?.DisconnectClient(player.OwnerClientId);
                return;
            }

            players.Add(player);
            players.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));

            if (players.Count >= GameRules.MinPlayersPerMatch && lobbyCountdown.Value <= 0f)
            {
                lobbyCountdown.Value = lobbyReadyCountdownSeconds;
                SetNetworkPhase(MatchPhase.Warmup);
            }
        }

        internal void UnregisterPlayer(ARStrikeNetworkPlayer player)
        {
            if (!IsServer || player == null)
                return;

            bool shouldTransferCore = matchStarted
                && player.IsCoreCarrier
                && matchState != null
                && !matchState.Objective.IsArmed;
            TeamSide previousTeam = player.Team;

            player.ServerAssignCoreCarrier(false);
            players.Remove(player);

            if (shouldTransferCore)
                TransferCoreCarrier(previousTeam);

            if (!matchStarted && players.Count < GameRules.MinPlayersPerMatch)
            {
                lobbyCountdown.Value = 0f;
                SetNetworkPhase(MatchPhase.WaitingForPlayers);
            }

            connectedPlayerCount.Value = players.Count;
        }

        internal bool CanApproveConnection(int currentlyConnected)
        {
            return IsServer
                && !matchStarted
                && currentlyConnected < GameRules.MaxPlayersPerMatch;
        }

        internal void TryInteractServer(ARStrikeNetworkPlayer player)
        {
            if (!IsServer || player == null || !player.IsAlive || !ServerAllowsMovement)
                return;

            if (matchState.Objective.Phase == CoreObjectivePhase.Inactive)
            {
                if (!player.IsCoreCarrier || player.Team != matchState.AttackingSide)
                    return;

                CoreSiteVolume site = CoreSiteVolume.FindContaining(player.transform.position);
                if (site == null)
                    return;

                if (!matchState.TryBeginPlant(
                        player.Team,
                        player.IsAlive,
                        true,
                        player.IsCoreCarrier,
                        site.SiteId))
                    return;

                plantOwnerClientId = player.OwnerClientId;
                plantDamageSequence = player.DamageSequence;
                activeSite.Value = site.SiteIndex;
                return;
            }

            if (matchState.Objective.Phase == CoreObjectivePhase.Active)
            {
                if (player.Team != matchState.DefendingSide)
                    return;

                CoreSiteVolume site = CoreSiteVolume.FindContaining(player.transform.position);
                if (site == null || site.SiteId != matchState.Objective.SiteId)
                    return;

                if (!matchState.TryBeginDisarm(player.Team, player.IsAlive, true))
                    return;

                disarmOwnerClientId = player.OwnerClientId;
                disarmDamageSequence = player.DamageSequence;
            }
        }

        internal void HandlePlayerEliminated(ARStrikeNetworkPlayer eliminated)
        {
            if (!IsServer || eliminated == null || matchState == null || !matchStarted)
                return;

            if (eliminated.IsCoreCarrier && !matchState.Objective.IsArmed)
            {
                eliminated.ServerAssignCoreCarrier(false);
                TransferCoreCarrier(eliminated.Team);
            }

            int blueAlive;
            int redAlive;
            CountAlivePlayers(out blueAlive, out redAlive);
            matchState.TryResolveElimination(blueAlive, redAlive);
            SyncNetworkState();
        }

        private void DiscoverSpawnedPlayers()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
                return;

            var clients = manager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject playerObject = clients[i].PlayerObject;
                if (playerObject == null)
                    continue;

                ARStrikeNetworkPlayer player = playerObject.GetComponent<ARStrikeNetworkPlayer>();
                if (player != null && !players.Contains(player))
                    RegisterPlayer(player);
            }
        }

        private void TickLobby()
        {
            if (players.Count < GameRules.MinPlayersPerMatch)
            {
                lobbyCountdown.Value = 0f;
                SetNetworkPhase(MatchPhase.WaitingForPlayers);
                return;
            }

            if (players.Count >= GameRules.MaxPlayersPerMatch)
            {
                StartMatch();
                return;
            }

            lobbyCountdown.Value = Mathf.Max(0f, lobbyCountdown.Value - Time.deltaTime);
            SetNetworkPhase(MatchPhase.Warmup);

            if (lobbyCountdown.Value <= 0f)
                StartMatch();
        }

        private void StartMatch()
        {
            if (!IsServer || matchStarted || players.Count < GameRules.MinPlayersPerMatch)
                return;

            players.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            if (!matchState.StartMatch(players.Count))
            {
                SetNetworkPhase(MatchPhase.WaitingForPlayers);
                return;
            }

            matchStarted = true;
            lobbyCountdown.Value = 0f;
            lastPreparedRound = 0;
            PrepareRound(matchState.RoundNumber);
            SyncNetworkState();
        }

        private void PrepareRound(int roundNumber)
        {
            if (!IsServer || matchState == null || roundNumber <= 0)
                return;

            lastPreparedRound = roundNumber;
            players.Sort((a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            int blueSpawnIndex = 0;
            int redSpawnIndex = 0;

            for (int i = 0; i < players.Count; i++)
            {
                TeamSide assignedTeam;
                if (!MatchTeamBalancer.TryGetTeamForSlot(i, players.Count, out assignedTeam))
                    continue;

                ARStrikeNetworkPlayer player = players[i];
                player.ServerAssignTeam(assignedTeam);
                player.ServerAssignCoreCarrier(false);

                int spawnIndex = assignedTeam == TeamSide.Red ? redSpawnIndex++ : blueSpawnIndex++;
                Transform spawn = FindSpawnForTeam(assignedTeam, spawnIndex);
                Vector3 position = spawn != null ? spawn.position : DefaultSpawnForTeam(assignedTeam, spawnIndex);
                Quaternion rotation = spawn != null ? spawn.rotation : DefaultSpawnRotation(assignedTeam);
                player.ServerResetForRound(position, rotation);
            }

            ARStrikeNetworkPlayer carrier = players.FirstOrDefault(
                p => p != null && p.IsAlive && p.Team == matchState.AttackingSide);

            if (carrier != null)
                carrier.ServerAssignCoreCarrier(true);
        }

        private Transform FindSpawnForTeam(TeamSide playerTeam, int spawnIndex)
        {
            string prefix = playerTeam == TeamSide.Red
                ? "Spawn_Red_Attackers_"
                : "Spawn_Blue_Defenders_";
            GameObject spawnObject = GameObject.Find(prefix + (spawnIndex + 1).ToString("00"));
            if (spawnObject != null)
                return spawnObject.transform;

            // Missing authored spawn markers fall back to separated team slots rather
            // than returning one shared legacy point and stacking four players together.
            return null;
        }

        private static Vector3 DefaultSpawnForTeam(TeamSide team, int spawnIndex)
        {
            float offset = (spawnIndex - 1.5f) * 1.9f;
            return team == TeamSide.Red
                ? new Vector3(offset, 0.1f, -29f)
                : new Vector3(offset, 0.1f, 29f);
        }

        private static Quaternion DefaultSpawnRotation(TeamSide team)
        {
            return team == TeamSide.Red
                ? Quaternion.identity
                : Quaternion.Euler(0f, 180f, 0f);
        }

        private bool EvaluatePlantConditions()
        {
            if (matchState.Objective.Phase != CoreObjectivePhase.Planting)
                return false;

            ARStrikeNetworkPlayer player = FindPlayer(plantOwnerClientId);
            if (player == null || !player.IsAlive || !player.IsCoreCarrier
                || player.Team != matchState.AttackingSide
                || player.DamageSequence != plantDamageSequence
                || player.ServerFireHeld
                || player.ServerMoveInput.sqrMagnitude > 0.025f)
                return false;

            CoreSiteVolume site = CoreSiteVolume.FindContaining(player.transform.position);
            return site != null && site.SiteId == matchState.Objective.SiteId;
        }

        private bool EvaluateDisarmConditions()
        {
            if (matchState.Objective.Phase != CoreObjectivePhase.Disarming)
                return false;

            ARStrikeNetworkPlayer player = FindPlayer(disarmOwnerClientId);
            if (player == null || !player.IsAlive
                || player.Team != matchState.DefendingSide
                || player.DamageSequence != disarmDamageSequence
                || player.ServerFireHeld
                || player.ServerMoveInput.sqrMagnitude > 0.025f)
                return false;

            CoreSiteVolume site = CoreSiteVolume.FindContaining(player.transform.position);
            return site != null && site.SiteId == matchState.Objective.SiteId;
        }

        private void TransferCoreCarrier(TeamSide attackingTeam)
        {
            if (!IsServer || matchState.Objective.IsArmed)
                return;

            foreach (ARStrikeNetworkPlayer player in players.OrderBy(p => p.OwnerClientId))
            {
                if (player != null && player.IsAlive && player.Team == attackingTeam)
                {
                    player.ServerAssignCoreCarrier(true);
                    return;
                }
            }
        }

        private ARStrikeNetworkPlayer FindPlayer(ulong clientId)
        {
            return players.FirstOrDefault(
                p => p != null && p.IsSpawned && p.OwnerClientId == clientId);
        }

        private void CountAlivePlayers(out int blueAlive, out int redAlive)
        {
            blueAlive = 0;
            redAlive = 0;

            for (int i = 0; i < players.Count; i++)
            {
                ARStrikeNetworkPlayer player = players[i];
                if (player == null || !player.IsSpawned || !player.IsAlive)
                    continue;

                if (player.Team == TeamSide.Blue)
                    blueAlive++;
                else
                    redAlive++;
            }
        }

        private void RemoveInvalidPlayers()
        {
            players.RemoveAll(p => p == null || !p.IsSpawned);
        }

        private void SyncNetworkState()
        {
            if (!IsServer || matchState == null)
                return;

            SetNetworkPhase(matchStarted ? matchState.Phase : (players.Count >= 2 ? MatchPhase.Warmup : MatchPhase.WaitingForPlayers));

            if (matchStarted)
            {
                networkRound.Value = matchState.RoundNumber;
                blueScore.Value = matchState.BlueRounds;
                redScore.Value = matchState.RedRounds;
                objectivePhase.Value = (byte)matchState.Objective.Phase;
                objectiveTime.Value = matchState.Objective.CountdownRemaining;
                objectiveProgress.Value = matchState.Objective.Phase == CoreObjectivePhase.Planting
                    ? matchState.Objective.PlantProgress
                    : matchState.Objective.DisarmProgress;
                phaseTime.Value = matchState.Phase == MatchPhase.LiveRound
                    ? matchState.LiveRoundTimeRemaining
                    : matchState.PhaseTimeRemaining;

                if (matchState.Objective.SiteId == "B")
                    activeSite.Value = 1;
                else if (matchState.Objective.SiteId == "A")
                    activeSite.Value = 0;
                else
                    activeSite.Value = byte.MaxValue;
            }
        }

        private void SetNetworkPhase(MatchPhase value)
        {
            if (IsServer)
                networkPhase.Value = (byte)value;
        }

        private void ResetNetworkScores()
        {
            if (!IsServer)
                return;

            networkRound.Value = 0;
            blueScore.Value = 0;
            redScore.Value = 0;
            phaseTime.Value = 0f;
            objectivePhase.Value = (byte)CoreObjectivePhase.Inactive;
            objectiveTime.Value = 0f;
            objectiveProgress.Value = 0f;
            activeSite.Value = byte.MaxValue;
            connectedPlayerCount.Value = 0;
        }
    }
}
