#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MarsOutpost.Editor
{
    /// <summary>
    /// Configures all CC0 Quaternius rigged HUMAN Astronaut & Crew FBX imports
    /// (looping Idle/Walk/Run + Jump/Wave clips + native Sci-Fi Suit materials)
    /// and builds native AnimatorControllers for selectable heroes and crewmates.
    /// </summary>
    public static class AstronautRigSetup
    {
        public const string CommanderFbxPath = "Assets/Models/AstronautHuman/Spacesuit_SciFi.fbx";
        public const string ScienceFbxPath   = "Assets/Models/AstronautHuman/SciFi_Female.fbx";
        public const string RangerFbxPath    = "Assets/Models/AstronautHuman/Adventurer.fbx";
        public const string PilotFbxPath     = "Assets/Models/AstronautHuman/Soldier.fbx";
        public const string MedicFbxPath     = "Assets/Models/AstronautHuman/Doctor_Female_Young.fbx";
        public const string TechFbxPath      = "Assets/Models/AstronautHuman/Worker_Male.fbx";

        public static readonly string[] HeroPaths =
        {
            CommanderFbxPath,
            ScienceFbxPath,
            RangerFbxPath,
            PilotFbxPath
        };

        private static readonly Dictionary<string, RuntimeAnimatorController> Controllers = new Dictionary<string, RuntimeAnimatorController>();
        public static RuntimeAnimatorController PlayerControllerAsset { get; private set; }

        public static void EnsureAllReady()
        {
            Directory.CreateDirectory("Assets/Generated");
            Controllers.Clear();

            string[] fbxPaths =
            {
                CommanderFbxPath, ScienceFbxPath,
                RangerFbxPath, PilotFbxPath,
                MedicFbxPath, TechFbxPath
            };

            foreach (string path in fbxPaths)
            {
                if (!File.Exists(path)) continue;
                ConfigureFbxImporter(path);
                string ctrlName = Path.GetFileNameWithoutExtension(path) + "_HumanAnim.controller";
                string ctrlPath = "Assets/Generated/" + ctrlName;
                Controllers[path] = BuildControllerForFbx(path, ctrlPath);
            }

            PlayerControllerAsset = GetControllerForFbx(CommanderFbxPath);
            AssetDatabase.SaveAssets();
        }

        public static RuntimeAnimatorController GetControllerForFbx(string fbxPath)
        {
            return Controllers.TryGetValue(fbxPath, out var c) ? c : PlayerControllerAsset;
        }

        private static void ConfigureFbxImporter(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) return;

            bool dirty = false;
            if (imp.animationType != ModelImporterAnimationType.Generic)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                dirty = true;
            }
            if (!imp.importAnimation)
            {
                imp.importAnimation = true;
                dirty = true;
            }

            var clips = imp.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                var current = imp.clipAnimations;
                bool needsClipSetup = current == null || current.Length != clips.Length;
                var target = needsClipSetup ? clips : current;

                for (int i = 0; i < target.Length; i++)
                {
                    string n = target[i].name.ToLowerInvariant();
                    bool shouldLoop =
                        n.EndsWith("|idle") || n.Equals("idle") ||
                        n.EndsWith("|idle_neutral") || n.Equals("idle_neutral") ||
                        n.EndsWith("|walk") || n.Equals("walk") ||
                        n.EndsWith("|run") || n.Equals("run");

                    if (target[i].loopTime != shouldLoop)
                    {
                        target[i].loopTime = shouldLoop;
                        dirty = true;
                    }
                }

                if (needsClipSetup || dirty)
                    imp.clipAnimations = target;
            }

            if (dirty)
                imp.SaveAndReimport();
        }

        private static AnimationClip FindClip(string fbxPath, params string[] candidates)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToArray();

            foreach (string suffix in candidates)
            {
                var exact = all.FirstOrDefault(c =>
                    c.name.EndsWith("|" + suffix, StringComparison.OrdinalIgnoreCase) ||
                    c.name.Equals(suffix, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
            }

            foreach (string suffix in candidates)
            {
                var partial = all.FirstOrDefault(c =>
                    c.name.ToLowerInvariant().Contains(suffix.ToLowerInvariant()));
                if (partial != null) return partial;
            }

            return all.FirstOrDefault();
        }

        private static RuntimeAnimatorController BuildControllerForFbx(string fbxPath, string ctrlPath)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Wave", AnimatorControllerParameterType.Trigger);

            var parameters = ctrl.parameters;
            parameters[1].defaultBool = true;
            ctrl.parameters = parameters;

            var sm = ctrl.layers[0].stateMachine;

            var idleClip = FindClip(fbxPath, "Idle_Neutral", "Idle");
            var walkClip = FindClip(fbxPath, "Walk") ?? idleClip;
            var runClip = FindClip(fbxPath, "Run") ?? walkClip;
            var jumpClip = FindClip(fbxPath, "Jump", "Roll", "Run") ?? walkClip;
            var jumpIdleClip = FindClip(fbxPath, "Jump_Idle", "Jump", "Roll") ?? jumpClip;
            var waveClip = FindClip(fbxPath, "Wave", "Victory", "Interact") ?? idleClip;

            var idle = sm.AddState("Idle");
            idle.motion = idleClip;
            sm.defaultState = idle;

            var walk = sm.AddState("Walk");
            walk.motion = walkClip;

            var run = sm.AddState("Run");
            run.motion = runClip;

            var jump = sm.AddState("Jump");
            jump.motion = jumpClip;

            var jumpIdle = sm.AddState("JumpIdle");
            jumpIdle.motion = jumpIdleClip;

            var wave = sm.AddState("Wave");
            wave.motion = waveClip;

            var tIdleWalk = idle.AddTransition(walk);
            tIdleWalk.hasExitTime = false;
            tIdleWalk.duration = 0.1f;
            tIdleWalk.AddCondition(AnimatorConditionMode.Greater, 0.08f, "Speed");

            var tWalkIdle = walk.AddTransition(idle);
            tWalkIdle.hasExitTime = false;
            tWalkIdle.duration = 0.12f;
            tWalkIdle.AddCondition(AnimatorConditionMode.Less, 0.05f, "Speed");

            var tWalkRun = walk.AddTransition(run);
            tWalkRun.hasExitTime = false;
            tWalkRun.duration = 0.12f;
            tWalkRun.AddCondition(AnimatorConditionMode.Greater, 0.55f, "Speed");

            var tRunWalk = run.AddTransition(walk);
            tRunWalk.hasExitTime = false;
            tRunWalk.duration = 0.12f;
            tRunWalk.AddCondition(AnimatorConditionMode.Less, 0.45f, "Speed");

            var tAnyJump = sm.AddAnyStateTransition(jump);
            tAnyJump.hasExitTime = false;
            tAnyJump.duration = 0.06f;
            tAnyJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            var tJumpAir = jump.AddTransition(jumpIdle);
            tJumpAir.hasExitTime = true;
            tJumpAir.exitTime = 0.72f;
            tJumpAir.duration = 0.1f;
            tJumpAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            var tJumpLand = jump.AddTransition(idle);
            tJumpLand.hasExitTime = true;
            tJumpLand.exitTime = 0.85f;
            tJumpLand.duration = 0.12f;
            tJumpLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            var tAirLand = jumpIdle.AddTransition(idle);
            tAirLand.hasExitTime = false;
            tAirLand.duration = 0.1f;
            tAirLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            var tAnyWave = sm.AddAnyStateTransition(wave);
            tAnyWave.hasExitTime = false;
            tAnyWave.duration = 0.1f;
            tAnyWave.AddCondition(AnimatorConditionMode.If, 0f, "Wave");

            var tWaveDone = wave.AddTransition(idle);
            tWaveDone.hasExitTime = true;
            tWaveDone.exitTime = 0.9f;
            tWaveDone.duration = 0.15f;

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }
    }
}
#endif
