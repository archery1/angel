import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def read(relative_path: str) -> str:
    path = ROOT / relative_path
    assert path.is_file(), f"Required file is missing: {relative_path}"
    content = path.read_text(encoding="utf-8")
    assert content.strip(), f"Required file is empty: {relative_path}"
    return content

manifest = json.loads(read("Packages/manifest.json"))
dependencies = manifest.get("dependencies", {})
assert dependencies.get("com.unity.netcode.gameobjects") == "3.3.1", "Unity 6000.7 should use NGO 3.3.1"
assert dependencies.get("com.unity.transport") == "6.7.0", "NGO 3.3.1 requires Unity Transport 6.7.0"
assert dependencies.get("com.unity.services.authentication") == "3.8.0", "Unity 6000.7 uses the released Authentication SDK 3.8.0"
assert "com.unity.ugui" not in dependencies, "uGUI is editor-bound as a Unity 6000.7 core package"

version = read("ProjectSettings/ProjectVersion.txt")
assert "6000.7.1f1" in version, "Unexpected Unity Editor version"

rules = read("Assets/ARStrike/Scripts/Core/GameRules.cs")
assert "MinPlayersPerMatch = 2" in rules and "MaxPlayersPerMatch = 8" in rules
assert "SprintSpeed = 6.2f" in rules and "WalkSpeed = 4.5f" in rules
assert "RegulationRounds = 9" in rules and "RoundsToWin = 5" in rules
assert "LoadoutPhaseSeconds = 12f" in rules and "RoundResultSeconds = 4f" in rules

catalog = read("Assets/ARStrike/Scripts/Weapons/WeaponCatalog.cs")
assert catalog.count("new WeaponDefinition(") == 5, "Exactly five weapon balance profiles are required"
for weapon_id in ("FreeRifleA", "FreeRifleB", "PremiumRifleA", "PremiumRifleB", "PremiumRifleC"):
    assert f"WeaponId.{weapon_id}" in catalog, f"Missing weapon profile: {weapon_id}"
assert re.search(
    r"WeaponId\.FreeRifleA,\s*\"Free Rifle A\",\s*WeaponAvailability\.Free,\s*"
    r"WeaponFireMode\.Automatic,\s*60,\s*3",
    catalog,
), "Free Rifle A must have three 60-round magazines"

ammo = read("Assets/ARStrike/Scripts/Weapons/WeaponAmmoState.cs")
assert "TryConsumeRound()" in ammo and "TryReload()" in ammo
assert "reserveRounds -= roundsToLoad" in ammo, "Reload must consume reserve ammunition"

weapon_controller = read("Assets/ARStrike/Scripts/Weapons/WeaponController.cs")
assert "ammo.TryConsumeRound()" in weapon_controller
assert "Physics.Raycast(" in weapon_controller and "definition.EffectiveRange" in weapon_controller
assert "RequestReload()" in weapon_controller and "WaitForSeconds(definition.ReloadSeconds)" in weapon_controller
assert weapon_controller.index("ammo.TryConsumeRound()") < weapon_controller.index("FireHitscan();"), "A shot must consume ammunition before applying its hit"
assert "ReloadDuration" in weapon_controller, "Practice viewmodel needs the selected weapon reload duration"

practice_viewmodel = read("Assets/ARStrike/Scripts/Player/ARStrikePracticeViewModel.cs")
for required in ("Practice_Rifle_Free_Rifle_A", "Right_Sleeve", "Left_Sleeve",
                 "Rifle_Receiver", "Rifle_Reflex_Optic", "Rifle_Magazine",
                 "ShotFired += HandleShotFired", "ReloadStarted += HandleReloadStarted",
                 "ReloadCompleted += HandleReloadCompleted", "player.IsAiming",
                 "player.IsSprinting", "magazineDrop", "recoil"):
    assert required in practice_viewmodel, f"Missing offline first-person presentation feature: {required}"

practice_bootstrap = read("Assets/ARStrike/Scripts/Gameplay/ARStrikeGameBootstrap.cs")
assert "cameraObject.AddComponent<ARStrikePracticeViewModel>()" in practice_bootstrap
assert "viewModel.Configure(camera, controller, weapon)" in practice_bootstrap
assert "CreateWeaponView(" not in practice_bootstrap
for required in ("CreatePracticeTargetModel", "Target_Helmet", "Target_Armor_Plate",
                 "Target_Arm_Left", "Target_Leg_Right", "CapsuleCollider",
                 "CreateTargetPart", "TrainingDummy"):
    assert required in practice_bootstrap, f"Missing generated tactical practice target: {required}"

movement = read("Assets/ARStrike/Scripts/Player/FirstPersonPlayerController.cs")
for required in ("CharacterController", "characterController.Move(", "AddTouchLookInput", "SetCrouch", "RequestJump", "SetAimInput", "SetSprintInput", "GameRules.SprintSpeed", "targetFov = aiming ? 52f : sprinting ? 82f"):
    assert required in movement, f"Missing player movement feature: {required}"

hud = read("Assets/ARStrike/Scripts/UI/ARStrikeMobileHud.cs")
for required in ("VirtualJoystick", "VirtualLookPad", "MobileAction.Fire", "MobileAction.Reload", "MobileAction.Crouch", "MobileAction.Jump", "MobileAction.Aim", "MobileAction.Sprint", "SetAimInput", "SetSprintInput", "CreateLobbyButton", "Back_To_Lobby_Button", "SceneManager.LoadScene"):
    assert required in hud, f"Missing mobile HUD control: {required}"

builder = read("Assets/ARStrike/Editor/StarterProjectBuilder.cs")
assert "root.AddComponent<ARStrikeGameBootstrap>()" in builder
assert "GeneratePracticeSceneForBatchBuild" in builder
assert "ARStrikeArenaArtBuilder.CreateArena(scene)" in builder
assert "ARStrike_Prototype.unity" in builder

team_balancer = read("Assets/ARStrike/Scripts/Match/MatchTeamBalancer.cs")
round_rules = read("Assets/ARStrike/Scripts/Match/MatchRoundRules.cs")
objective_rules = read("Assets/ARStrike/Scripts/Match/CoreObjectiveState.cs")
match_state = read("Assets/ARStrike/Scripts/Match/CoreBreachMatchState.cs")
assert "TryGetTeamForSlot" in team_balancer and "TryGetTeamSizes" in team_balancer
assert "ShouldSwitchSides" in round_rules and "GetAttackingSide" in round_rules and "TryGetWinner" in round_rules
for required in ("TryBeginPlant", "AdvancePlant", "TryBeginDisarm", "AdvanceActiveTime", "Detonated", "Disarmed"):
    assert required in objective_rules, f"Missing Core objective rule: {required}"
for required in ("StartMatch", "TryBeginPlant", "TryBeginDisarm", "TryResolveElimination", "CompleteRound"):
    assert required in match_state, f"Missing match state rule: {required}"

network_player = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkPlayer.cs")
for required in ("[Rpc(SendTo.Server)]", "ApplyServerInput", "ServerPerformHitscan", "ServerApplyHit",
                 "NetworkVariable<int> health", "NetworkVariable<int> magazineRounds",
                 "NetworkVariable<bool> vestActive", "NetworkVariable<Vector2> roundSpawnState",
                 "CurrentWeaponName", "ServerAllowsCombat", "UpdateSpectatorCamera",
                 "roundSpawnState.OnValueChanged", "characterController.enabled = IsServer && alive"):
    assert required in network_player, f"Missing server-authoritative player feature: {required}"

arena_art = read("Assets/ARStrike/Editor/ARStrikeArenaArtBuilder.cs")
for required in ("CreateNetworkPlayerPrefab", "CreateSoldierModel", "CreateThirdPersonWeapons",
                 "Character_Visuals", "Core_Site", "Spawn_Red_Attackers_", "Spawn_Blue_Defenders_",
                 "M_ContainerBlue", "M_ContainerRed", "Helmet_Visor", "Weapon_Receiver",
                 "Core_Site_A", "Core_Site_B",
                 "head.AddComponent<SphereCollider>()", "EnsureFolder(MaterialFolder)", "ResolveMaterialColor", "parent.root.gameObject.isStatic",
                 "M_ContainerBlue", "M_Vest", "M_WeaponAccent", "CreateArenaLight"):
    assert required in arena_art, f"Missing generated arena/player-art feature: {required}"

visual_upgrade = read("Assets/ARStrike/Editor/ARStrikeVisualUpgradeBuilder.cs")
for required in ("EnrichSoldier", "EnrichThirdPersonWeapons", "EnrichArena",
                 "Operator_Equipment_Details", "Weapon_Detail_Set", "Industrial_Art_Detail_Set",
                 "label.text = siteLetter", 'name + "_Letter"',
                 "Knee_Pad_", "Radio_Antenna", "Precision_Optic_Tube",
                 "Upgrade Existing Arena and Player Visuals", "PrefabUtility.LoadPrefabContents",
                 "EditorSceneManager.OpenScene", "material.enableInstancing = true"):
    assert required in visual_upgrade, f"Missing generated tactical visual upgrade: {required}"
assert "ARStrikeVisualUpgradeBuilder.EnrichSoldier(player.transform)" in arena_art
assert "ARStrikeVisualUpgradeBuilder.EnrichThirdPersonWeapons(player.transform)" in arena_art
assert "ARStrikeVisualUpgradeBuilder.EnrichArena(root.transform)" in arena_art
assert "BuildSoldierAnimationRig(player.transform)" in arena_art
assert "player.AddComponent<ARStrikeProceduralSoldierAnimator>()" in arena_art
for pivot in ("UpperBody_Pivot", "Head_Pivot", "Hip_Left_Pivot", "Hip_Right_Pivot",
              "Knee_Left_Pivot", "Knee_Right_Pivot", "Foot_Left_Pivot", "Foot_Right_Pivot",
              "Shoulder_Left_Pivot", "Shoulder_Right_Pivot", "ThirdPerson_Weapons"):
    assert f'"{pivot}"' in arena_art, f"Missing generated soldier rig pivot: {pivot}"

animator = read("Assets/ARStrike/Scripts/Networking/ARStrikeProceduralSoldierAnimator.cs")
for required in ("SetAimPose", "SetReloading", "TriggerFire", "private void LateUpdate()",
                 "GameRules.WalkSpeed", "GameRules.SprintSpeed", "leftHip.localRotation",
                 "rightHip.localRotation", "leftKnee.localRotation", "rightKnee.localRotation",
                 "leftFoot.localRotation", "rightFoot.localRotation", "weaponRoot.localRotation"):
    assert required in animator, f"Missing procedural soldier animation feature: {required}"

for required in ("Weapon_Pistol_Slide", "Weapon_SMG_Foregrip", "Weapon_Optic_Riser",
                 "Weapon_Ejection_Port", "Weapon_Charging_Handle", "Weapon_Trigger_Guard",
                 "Weapon_Handguard_Slot_", "Weapon_Front_Sight"):
    assert required in arena_art, f"Missing detailed weapon geometry: {required}"

network_player = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkPlayer.cs")
for required in ("View_Glove_Knuckle_Right", "View_Foregrip", "View_Charging_Handle",
                 "View_Rear_Sight", "View_Reflex_Optic", "View_Precision_Optic"):
    assert required in network_player, f"Missing first-person weapon detail: {required}"

network_player = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkPlayer.cs")
for required in ("ammoByWeapon", "liveFreeWeaponSwap", "CreateLocalViewModel",
                 "ApplyWeaponVisual", "HandleVestChanged", "HandleCoreCarrierChanged",
                 "NetworkVariable<int> weaponId", "characterVisualRoot.localScale",
                 "characterController.height = 1.82f", "allVisualRenderers[i].enabled = alive && !IsOwner",
                 "NetworkVariable<int> hitConfirmSequence", "NetworkVariableReadPermission.Owner",
                 "HitConfirmSequence", "hitConfirmSequence.Value++", "HandleHitConfirmChanged",
                 "ShowHitConfirm", "viewModelBasePosition", "TriggerLocalShotFeedback",
                 "UpdateViewModelMotion", "viewModelRecoil", "selected.FireMode == WeaponFireMode.Automatic",
                 "SetAimInput(bool pressed)", "SetSprintInput(bool pressed)", "SetAimServerRpc",
                 "serverSprintHeld", "serverAiming ? 0.62f : 1f", "LookSensitivityMultiplier",
                 "NetworkVariable<bool> aimingState", "NetworkVariable<bool> reloadingState",
                 "NetworkVariable<int> fireSequence", "HandleAimingChanged", "HandleReloadingChanged",
                 "HandleFireSequenceChanged", "aimingState.Value = serverAiming",
                 "reloadingState.Value = true", "fireSequence.Value++", "FindDescendant",
                 "viewModelMagazine", "viewModelReloadStartTime"):
    assert required in network_player, f"Missing multiplayer player/weapon presentation feature: {required}"

network_match = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkMatchController.cs")
for required in ("DiscoverSpawnedPlayers", "CanApproveConnection", "TryInteractServer",
                 "EvaluatePlantConditions", "EvaluateDisarmConditions", "TransferCoreCarrier",
                 "ServerAssignTeam", "SyncNetworkState", "ObjectiveProgress", "ConnectedPlayerCount",
                 "matchRoomCloseRequested", "bootstrap.CloseMatchRoom()",
                 "FindSpawnForTeam(assignedTeam, spawnIndex)", "DefaultSpawnForTeam(assignedTeam, spawnIndex)",
                 "DefaultSpawnRotation(assignedTeam)", "blueSpawnIndex", "redSpawnIndex"):
    assert required in network_match, f"Missing network match feature: {required}"

network_bootstrap = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkBootstrap.cs")
for required in ("StartDedicatedServer", "StartDevelopmentHost", "StartClient",
                 "ConnectionApprovalCallback", "VerifyJoinTicket", "ARSTRIKE_GAME_SERVER_TOKEN",
                 "ConnectionData", "response.Pending = true", "/internal/tickets/consume",
                 "developmentHostRequested", "ARSTRIKE_MATCH_ID", "CloseMatchRoom",
                 "/internal/matches/", "ARSTRIKE_REGION", "ARSTRIKE_PUBLIC_ADDRESS",
                 "ARSTRIKE_PUBLIC_PORT", "ServerLeaseRoutine", "/internal/servers/register",
                 "/internal/servers/heartbeat", "heartbeat active", "ARSTRIKE_SERVER_LEASE_TOKEN",
                 "serverLeaseToken", "responseCode == 409", "ShutdownServerAfterMatchGrace",
                 "MatchServerShutdownGraceSeconds", "Application.Quit()", "leaseToken = serverLeaseToken"):
    assert required in network_bootstrap, f"Missing authenticated network bootstrap feature: {required}"

auth_script = read("Assets/ARStrike/Scripts/Networking/ARStrikeUnityAuthentication.cs")
for required in ("SignInAnonymouslyAsync", "AuthenticationService.Instance.AccessToken", "EnsureAuthenticatedAsync"):
    assert required in auth_script, f"Missing Unity Authentication feature: {required}"

matchmaking_client = read("Assets/ARStrike/Scripts/Networking/ARStrikeMatchmakingClient.cs")
for required in ("JoinQueueAndConnect", "StartNextMatch", "IsSearching", "previousMatchReleased",
                 "DisconnectForRematch", "/v1/queue/", "SetJoinTicket", "SetClientEndpoint", "StartClient"):
    assert required in matchmaking_client, f"Missing Unity matchmaking client feature: {required}"

ticket_dto = read("Assets/ARStrike/Scripts/Networking/ARStrikeJoinTicket.cs")
for required in ("ARStrikeJoinTicketPayload", "matchId", "ticket", "leaseToken", "ARStrikeTicketConsumeResponse"):
    assert required in ticket_dto, f"Missing join-ticket payload field: {required}"

server_registration_dto = read("Assets/ARStrike/Scripts/Networking/ARStrikeServerRegistration.cs")
for required in ("ARStrikeServerMatchRequest", "ARStrikeServerRegistrationRequest", "matchId", "leaseToken", "address", "port"):
    assert required in server_registration_dto, f"Missing dedicated-server registration field: {required}"

network_hud = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkMobileHud.cs")
for required in ("NetworkMobileAction.Fire", "NetworkMobileAction.Reload",
                 "NetworkMobileAction.Interact", "NetworkMobileAction.SwapFreeWeapon",
                 "VirtualJoystick", "ARStrikeNetworkLookPad", "ObjectiveProgress", "CurrentWeaponName",
                 "CreateMatchOverPanel", "StartNextMatch", "FIND NEXT MATCH", "Screen.safeArea",
                 "pressedColor", "Network_Safe_Area", "Network_Hit_Confirm",
                 "ShowHitConfirm", "hitConfirmUntil", '"HIT"', "NetworkMobileAction.Aim",
                 "NetworkMobileAction.Sprint", "CreateSensitivityControls", "SetLookSensitivityMultiplier",
                 "ShowDamageFeedback", "Network_Damage_Flash"):
    assert required in network_hud, f"Missing multiplayer mobile HUD feature: {required}"

site_volume = read("Assets/ARStrike/Scripts/Networking/CoreSiteVolume.cs")
assert "FindContaining" in site_volume and "bounds.ClosestPoint" in site_volume

lobby_hud = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkLobbyHud.cs")
for required in ("JoinQueueAndConnect", "LeaveQueue", "FIND MATCH", "CANCEL SEARCH",
                 "PRACTICE RANGE", "OpenPractice", "SceneManager.LoadScene",
                 "ARSTRIKE_Lobby_Canvas", "IsListening"):
    assert required in lobby_hud, f"Missing player-facing matchmaking lobby feature: {required}"

multiplayer_builder = read("Assets/ARStrike/Editor/MultiplayerProjectBuilder.cs")
assert "ARStrikeArenaArtBuilder.CreateNetworkPlayerPrefab(PlayerPrefabPath)" in multiplayer_builder
assert "ARStrikeArenaArtBuilder.CreateArena(scene)" in multiplayer_builder
assert "AddComponent<ARStrikeNetworkLobbyHud>()" in multiplayer_builder
assert "AR STRIKE/Generate Multiplayer Arena Scene" in multiplayer_builder
assert "InitializeOnLoadMethod" in multiplayer_builder
assert "GenerateMultiplayerAssetsAdditively()" in multiplayer_builder
assert "NewSceneMode.Additive" in multiplayer_builder
assert "if (System.IO.File.Exists(MultiplayerScenePath))" in multiplayer_builder
assert "ARStrike_NetworkPlayer.prefab" in multiplayer_builder
assert "ARStrike_NetworkPrefabs.asset" in multiplayer_builder
assert "networkPrefabList.Add(new NetworkPrefab { Prefab = playerPrefab })" in multiplayer_builder
assert "manager.NetworkConfig.Prefabs.NetworkPrefabsLists" in multiplayer_builder
assert "NetworkManager manager = managerObject.AddComponent<NetworkManager>()" in multiplayer_builder
assert "matchObject.AddComponent<NetworkObject>()" in multiplayer_builder
network_manager_block = multiplayer_builder.split("private static void CreateNetworkManager", 1)[1].split("private static void CreateCoreSite", 1)[0]
assert "managerObject.AddComponent<NetworkObject>()" not in network_manager_block, "NetworkManager service object must not be a replicated NetworkObject"

practice_builder = read("Assets/ARStrike/Editor/StarterProjectBuilder.cs")
assert "SaveCurrentModifiedScenesIfUserWants" in practice_builder
assert "AddSceneToBuildSettings(ScenePath)" in practice_builder
assert "EditorBuildSettings.scenes = new[]" not in practice_builder, "Practice scene generation must preserve other enabled scenes"
assert "AddSceneToBuildSettings(MultiplayerScenePath)" in multiplayer_builder
assert "AddComponent<ARStrikeMatchmakingClient>()" in multiplayer_builder

worker = read("cloudflare/ar-strike-matchmaking/src/index.js")
for required in ("export class QueueCoordinator", "export class MatchRoom",
                 "/internal/tickets/consume", "MATCHMAKING_SERVICE_TOKEN",
                 "GAME_SERVER_SERVICE_TOKEN", "transactionSync", "RETURNING player_id",
                 "matched_waiting_for_server", "JOIN_TICKET_TTL_SECONDS", "verifyUnityIdToken",
                 "UNITY_PROJECT_ID", "player-auth.services.api.unity.com/.well-known/jwks.json",
                 "authenticatedQueueRoute", "async releaseMatch(matchId)", "finished_at",
                 "CREATE TABLE IF NOT EXISTS match_status", "match_closed",
                 "releaseMatch(matchId)", "registerServer(matchId, leaseToken, address, port)",
                 "heartbeatServer(matchId, leaseToken)", "getServerEndpoint(matchId)",
                 "getNextUnassignedMatch(workerId)", "server_claims", "lease_until",
                 "lease_token", "server_assignments", "assignServer(matchId, workerId, leaseToken, claimExpiresAt)",
                 "serverLeaseToken: claim.lease_token", "validServerLeaseToken",
                 "getServerEndpointState(matchId)", "staleRegisteredServer",
                 "isCurrentServerLeaseHash", "async closeMatch(matchId, leaseToken)",
                 "expectedStaleLeaseToken", "server_claims.lease_token = ?",
                 "leaseTokenHash: row.lease_token_hash", "JOIN server_assignments",
                 "return this.ctx.storage.transactionSync", "endpoint_unavailable",
                 ".consumeTicket(body.matchId, body.ticket, body.leaseToken)",
                 ".closeMatch(matchId, body.leaseToken)", "server_lease_rejected",
                 "serverRegistrationRoute", "register|heartbeat", "nextMatchRoute",
                 "getNextUnassignedMatch(workerId)", "validPublicServerAddress"):
    assert required in worker, f"Missing matchmaking Worker security feature: {required}"

worker_config = json.loads(read("cloudflare/ar-strike-matchmaking/wrangler.jsonc"))
assert worker_config["name"] == "ar-strike-matchmaking"
bindings = {item["name"]: item["class_name"] for item in worker_config["durable_objects"]["bindings"]}
assert bindings.get("MATCH_QUEUES") == "QueueCoordinator"
assert bindings.get("MATCH_ROOMS") == "MatchRoom"
migration = worker_config["migrations"][0]
assert set(migration["new_sqlite_classes"]) == {"QueueCoordinator", "MatchRoom"}

android_build = read("Assets/ARStrike/Editor/ARStrikeAndroidBuild.cs")
for required in ("BuildDevelopmentApkBatch", "GeneratePracticeSceneForBatchBuild()", "GenerateForBatchBuild()", "AndroidArchitecture.ARM64",
                 "ScriptingImplementation.IL2CPP", "BuildOptions.Development",
                 "AR-STRIKE-Android-Development.apk", "EditorApplication.Exit(1)"):
    assert required in android_build, f"Missing reproducible Android build feature: {required}"

android_builder_workflow = read(".github/workflows/android-development-build.yml")
for required in ("workflow_dispatch:", "game-ci/unity-builder@v4", "targetPlatform: Android",
                 "buildMethod: ARStrike.Editor.ARStrikeAndroidBuild.BuildDevelopmentApkBatch",
                 "secrets.UNITY_LICENSE", "actions/upload-artifact@v4",
                 "AR-STRIKE-Android-Development.apk"):
    assert required in android_builder_workflow, f"Missing Android build workflow contract: {required}"

read("cloudflare/ar-strike-matchmaking/README.md")
read("fleet-manager/README.md")
read("fleet-manager/lib.mjs")
read("fleet-manager/manager.mjs")
read("fleet-manager/manager.test.mjs")
read("Assets/ARStrike/Docs/CORE_BREACH_RULESET.md")
read("Assets/ARStrike/Docs/NETWORKING_PLAN.md")
read("ci/DomainRulesTests/ARStrike.DomainRulesTests.csproj")
read("ci/DomainRulesTests/Program.cs")
read("ci/DomainRulesTests/UnityEngineStubs.cs")
source_files = list((ROOT / "Assets/ARStrike").rglob("*.cs"))
assert source_files, "No C# source files found"
assert all(path.stat().st_size > 0 for path in source_files), "An empty C# source file was found"

print(f"Validated {len(source_files)} C# files, NGO/Transport package versions, weapon/ammo rules, Core Breach state machines, authenticated ticket approval and Cloudflare matchmaking contracts.")
print("This is repository/source validation only; Unity Editor compilation, scene/prefab generation, Android device testing and public dedicated-server connectivity remain separate release gates.")


# Mobile input lifecycle and multi-touch regression guards.
joystick = read("Assets/ARStrike/Scripts/UI/VirtualJoystick.cs")
for required in ("OnApplicationFocus", "OnApplicationPause", "ResetInputState",
                 "activePointerId = int.MinValue", "Value = Vector2.zero"):
    assert required in joystick, f"Missing mobile joystick cancellation behavior: {required}"

mobile_button = read("Assets/ARStrike/Scripts/UI/MobileActionButton.cs")
for required in ("activePointerId = eventData.pointerId",
                 "eventData.pointerId == activePointerId",
                 "OnApplicationFocus", "OnApplicationPause",
                 "activePointerId = int.MinValue"):
    assert required in mobile_button, f"Missing offline mobile button input guard: {required}"

network_hud = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkMobileHud.cs")
network_button_start = network_hud.rfind("public sealed class ARStrikeNetworkActionButton")
assert network_button_start >= 0, "Missing multiplayer mobile action button component"
network_button = network_hud[network_button_start:]
for required in ("activePointerId = eventData.pointerId",
                 "eventData.pointerId == activePointerId",
                 "OnApplicationFocus", "OnApplicationPause",
                 "activePointerId = int.MinValue"):
    assert required in network_button, f"Missing multiplayer mobile button input guard: {required}"


# Server-side stale-input timeout regression guard.
network_player = read("Assets/ARStrike/Scripts/Networking/ARStrikeNetworkPlayer.cs")
assert "ServerInputTimeoutSeconds = 0.75f" in network_player, "Server input must have a bounded stale-input timeout"
stale_input_block = network_player[network_player.index("private void SimulateServerMovement()"):]
for required in ("Time.unscaledTime - lastServerInputTime > ServerInputTimeoutSeconds",
                 "serverMoveInput = Vector2.zero", "serverSprintHeld = false",
                 "serverAiming = false", "serverFireHeld = false",
                 "pendingSemiAutomaticShot = false", "aimingState.Value = false"):
    assert required in stale_input_block, f"Missing stale server input release: {required}"


# Offline practice HUD safe-area regression guard.
practice_hud = read("Assets/ARStrike/Scripts/UI/ARStrikeMobileHud.cs")
for required in ("Practice_Safe_Area", "Screen.safeArea", "safeAreaRoot.anchorMin",
                 "safeAreaRoot.anchorMax", "ApplySafeArea()"):
    assert required in practice_hud, f"Missing offline HUD safe-area support: {required}"


// Crosshair graphics must never intercept mobile look-pad touches.
for hud_path in ("Assets/ARStrike/Scripts/UI/ARStrikeMobileHud.cs",
                 "Assets/ARStrike/Scripts/Networking/ARStrikeNetworkMobileHud.cs"):
    hud_source = read(hud_path)
    assert hud_source.count("CreateCrosshairPart(") >= 6, f"Crosshair helper not used for all segments: {hud_path}"
    assert "image.raycastTarget = false;" in hud_source, f"Crosshair can intercept touch input: {hud_path}"
