using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AstraPosture.Editor
{
    // Run only on the local, extracted vanilla clips. Game assets are not distributed.
    public static class BuildSlimPosture
    {
        static readonly Dictionary<string, float> Insets = new Dictionary<string, float> {
            { "IdleTweaked", .10f }, { "Walk New", .36f }, { "Jog New", .08f }, { "Jog New Fast", .08f }, { "Run New", .10f },
            { "Walk New Sword Right", .24f }, { "Jog New Sword Right", .24f },
            { "Jog New Sword Right Fast", .24f }, { "Run New Sword Right", .28f },
            { "Walk New Dual Wield", .24f }, { "Jog New Dual Wield", .24f },
            { "Jog New Dual Wield Fast", .24f }, { "Run New Dual Wield", .28f }
        };
        static readonly string[] Names = Insets.Keys.ToArray();
        static readonly Dictionary<string, float> RuntimeLengths = new Dictionary<string, float> {
            { "IdleTweaked", 1.93333352f }, { "Walk New", 1f }, { "Jog New", 1f }, { "Jog New Fast", .866666734f }, { "Run New", .6666667f },
            { "Walk New Sword Right", 1f }, { "Jog New Sword Right", 1f },
            { "Jog New Sword Right Fast", .866666734f }, { "Run New Sword Right", .6666667f },
            { "Walk New Dual Wield", 1f }, { "Jog New Dual Wield", 1f },
            { "Jog New Dual Wield Fast", .866666734f }, { "Run New Dual Wield", .6666667f }
        };
        static readonly HashSet<string> ArmMuscles = new HashSet<string> { "Left Arm Down-Up", "Right Arm Down-Up", "Left Shoulder Down-Up", "Right Shoulder Down-Up", "Left Arm Twist In-Out", "Right Arm Twist In-Out" };
        [Serializable]sealed class ClearanceSet{public ClearanceClip[] clips;}
        [Serializable]sealed class ClearanceClip{public string name;public float baselineTwistDelta;public float[] left,right;}
        static float Envelope(float[] values,float phase){float p=Mathf.Repeat(phase,1)*values.Length;int i=Mathf.FloorToInt(p),n=values.Length;float t=p-i;float a=values[(i+n-1)%n],b=values[i%n],c=values[(i+1)%n],d=values[(i+2)%n];return .5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t);}
        static AnimationCurve ClearanceCurve(AnimationCurve source,ClearanceClip fit,bool left,float duration){
            float[] envelope=left?fit.left:fit.right;if(envelope==null||envelope.Length!=48)throw new InvalidOperationException("Missing per-arm clearance envelope");int count=Mathf.CeilToInt(duration*120);var keys=new Keyframe[count+1];
            Func<float,float> correction=t=>Envelope(envelope,t/duration);const float eps=.0001f;
            for(int i=0;i<=count;i++){float time=i*duration/count;float value=source.Evaluate(time)+fit.baselineTwistDelta+correction(time);float nativeDerivative=i==0?source.keys[0].outTangent:i==count?source.keys[source.length-1].inTangent:(source.Evaluate(time+eps)-source.Evaluate(time-eps))/(2*eps);float tangent=nativeDerivative+(correction(time+eps)-correction(time-eps))/(2*eps);if(value< -1||value>1)throw new InvalidOperationException("Clearance muscle out of range");keys[i]=new Keyframe(time,value,tangent,tangent);}
            var curve=new AnimationCurve(keys);curve.preWrapMode=source.preWrapMode;curve.postWrapMode=source.postWrapMode;return curve;
        }

        [MenuItem("Astra/Build Slim posture preview")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/SlimClips");
            Directory.CreateDirectory("Assets/BaselineClips");
            Directory.CreateDirectory("Build/WindowsPreview");
            var paths = new List<string>();
            var baselinePaths = new List<string>();
            var clearance=JsonUtility.FromJson<ClearanceSet>(File.ReadAllText("Assets/hand-twist-envelopes.json"));
            var receipt = new StringBuilder("Slim posture 0.9.4: run/sprint retain native motion with only a small constant upper-arm distance correction. Walk, idle and drawn carrying stay 0.9.3.\n");
            foreach (string name in Names)
            {
                float inset=Insets[name];
                bool vanillaRun=name=="Jog New"||name=="Jog New Fast"||name=="Run New";
                string sourcePath = "Assets/SourceClips/" + name + ".anim";
                var original = AssetDatabase.LoadAssetAtPath<AnimationClip>(sourcePath);
                if (original == null || !original.humanMotion || !original.isLooping)
                    throw new InvalidOperationException("Expected looping humanoid source: " + sourcePath);
                string originalFingerprint = Fingerprint(original, false);
                var baseline=UnityEngine.Object.Instantiate(original);baseline.name=name;
                float importedLength=original.length;
                NormalizePadding(baseline,RuntimeLengths[name]);
                if(Mathf.Abs(baseline.length-RuntimeLengths[name])>.00001f)
                    throw new InvalidOperationException("Normalized duration differs from the current game's clip: "+name+" length="+baseline.length);
                var edited = UnityEngine.Object.Instantiate(baseline);
                edited.name = name;
                var bindings = AnimationUtility.GetCurveBindings(edited);
                int changed = 0;
                foreach (var binding in bindings)
                {
                    if (binding.type != typeof(Animator) || binding.path != "" || !ArmMuscles.Contains(binding.propertyName)) continue;
                    if(name=="IdleTweaked"&&binding.propertyName.Contains("Twist"))continue;
                    if(vanillaRun&&binding.propertyName!="Left Arm Down-Up"&&binding.propertyName!="Right Arm Down-Up")continue;
                    var curve = AnimationUtility.GetEditorCurve(edited, binding);
                    if (curve == null || curve.length == 0) throw new InvalidOperationException("Empty arm curve: " + binding.propertyName);
                    var fit=vanillaRun?null:clearance.clips.SingleOrDefault(c=>c.name==name);
                    if(fit!=null&&binding.propertyName.Contains("Twist")){AnimationUtility.SetEditorCurve(edited,binding,ClearanceCurve(curve,fit,binding.propertyName.StartsWith("Left"),RuntimeLengths[name]));changed++;continue;}
                    var keys = curve.keys;
                    for (int i = 0; i < keys.Length; i++)
                    {
                        // No clamping: fail if an offset would leave the humanoid muscle range.
                        var key = keys[i];
                        bool weapon=name.Contains("Sword")||name.Contains("Dual Wield");
                        float twist=weapon?(name.StartsWith("Run")?.08f:.06f):name=="Walk New"?-.16f:name=="Jog New"?-.24f:name=="Jog New Fast"?-.20f:-.08f;
                        float adjustment=binding.propertyName.Contains("Twist")?twist:binding.propertyName.Contains("Shoulder")?(weapon?.01f:.02f):inset;
                        if (key.value - adjustment < -1 || key.value - adjustment > 1)
                            throw new InvalidOperationException("Muscle limit exceeded: " + name + "/" + binding.propertyName);
                        key.value -= adjustment;
                        keys[i] = key;
                    }
                    curve.keys = keys;
                    AnimationUtility.SetEditorCurve(edited, binding, curve);
                    changed++;
                }
                if (changed != (vanillaRun?2:name=="IdleTweaked"?4:6)) throw new InvalidOperationException("Unexpected number of targeted shoulder/arm curves in " + name + "; found " + changed);
                if (Fingerprint(baseline, true) != Fingerprint(edited, true))
                    throw new InvalidOperationException("An untargeted curve, event, timing or root-motion setting changed: " + name);
                if (Fingerprint(original, false) != originalFingerprint)
                    throw new InvalidOperationException("Original clip was modified: " + name);
                string destination = "Assets/SlimClips/" + name + ".anim";
                SaveGeneratedClip(edited, destination);
                string baselinePath="Assets/BaselineClips/"+name+".anim";
                SaveGeneratedClip(baseline,baselinePath);baselinePaths.Add(baselinePath);
                paths.Add(destination);
                receipt.AppendLine(name + ": imported duration="+importedLength.ToString("R",CultureInfo.InvariantCulture)+"; runtime duration=" + RuntimeLengths[name].ToString("R", CultureInfo.InvariantCulture)
                    + "; targeted shoulder/arm curves changed="+changed+"; all other curves, events and clip settings identical; source unchanged.");
            }
            AssetDatabase.SaveAssets();
            var result = BuildPipeline.BuildAssetBundles("Build/WindowsPreview", new[] {
                new AssetBundleBuild { assetBundleName = "slimposture", assetNames = paths.ToArray() },
                new AssetBundleBuild { assetBundleName = "posturebaseline", assetNames = baselinePaths.ToArray() }
            }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
            if (result == null) throw new InvalidOperationException("Asset bundle build failed");
            File.WriteAllText("Build/WindowsPreview/validation.txt", receipt.ToString());
            Debug.Log("Astra posture preview bundle built and validated. In-game replacement verification still required.");
        }

        static void SaveGeneratedClip(AnimationClip clip,string path)
        {
            if(!path.StartsWith("Assets/SlimClips/",StringComparison.Ordinal)&&!path.StartsWith("Assets/BaselineClips/",StringComparison.Ordinal)&&!path.StartsWith("Assets/PreviousClips/",StringComparison.Ordinal))
                throw new InvalidOperationException("Not a generated-clip path: "+path);
            var existing=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(existing==null)AssetDatabase.CreateAsset(clip,path);
            else{EditorUtility.CopySerialized(clip,existing);EditorUtility.SetDirty(existing);UnityEngine.Object.DestroyImmediate(clip);}
        }

        // Rebuild the preserved, tested 0.9.0 offsets under unique asset identities.
        // Unity cannot load two versions of the same serialized bundle together.
        public static void BuildPreviousReference()
        {
            Directory.CreateDirectory("Assets/PreviousClips");Directory.CreateDirectory("Build/QAReference");
            var paths=new List<string>();
            var oldInsets=new Dictionary<string,float>{
                {"IdleTweaked",.10f},{"Walk New",.10f},{"Run New",.16f},
                {"Walk New Sword Right",.08f},{"Jog New Sword Right",.08f},{"Jog New Sword Right Fast",.08f},{"Run New Sword Right",.10f},
                {"Walk New Dual Wield",.08f},{"Jog New Dual Wield",.08f},{"Jog New Dual Wield Fast",.08f},{"Run New Dual Wield",.10f}
            };
            foreach(var pair in oldInsets)
            {
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/SourceClips/"+pair.Key+".anim");
                if(clip==null)throw new InvalidOperationException("Missing previous source "+pair.Key);
                var copy=UnityEngine.Object.Instantiate(clip);copy.name=pair.Key;
                NormalizePadding(copy,RuntimeLengths[pair.Key]);
                int changed=0;
                foreach(var binding in AnimationUtility.GetCurveBindings(copy))
                {
                    if(binding.type!=typeof(Animator)||binding.path!=""||!ArmMuscles.Contains(binding.propertyName)||binding.propertyName.Contains("Twist"))continue;
                    var curve=AnimationUtility.GetEditorCurve(copy,binding);var keys=curve.keys;
                    float adjustment=binding.propertyName.Contains("Shoulder")?(pair.Key.Contains("Sword")||pair.Key.Contains("Dual Wield")?.01f:.02f):pair.Value;
                    for(int i=0;i<keys.Length;i++){var key=keys[i];key.value-=adjustment;keys[i]=key;}
                    curve.keys=keys;AnimationUtility.SetEditorCurve(copy,binding,curve);changed++;
                }
                if(changed!=4)throw new InvalidOperationException("Previous clip must have four adjusted curves");
                string path="Assets/PreviousClips/"+pair.Key+".anim";
                SaveGeneratedClip(copy,path);paths.Add(path);
            }
            AssetDatabase.SaveAssets();
            var result=BuildPipeline.BuildAssetBundles("Build/QAReference",new[]{new AssetBundleBuild{assetBundleName="postureprevious",assetNames=paths.ToArray()}},BuildAssetBundleOptions.ChunkBasedCompression,BuildTarget.StandaloneWindows64);
            if(result==null)throw new InvalidOperationException("Previous reference repack failed");
        }

        internal static void NormalizePadding(AnimationClip clip,float duration)
        {
            // AssetRipper appends a helper frame beyond the original runtime stop time.
            // Trim that export-only frame in a copy; do not rescale any key times.
            if(clip.length<duration-.00001f||clip.length>duration+1f/clip.frameRate+.0001f)
                throw new InvalidOperationException("Unexpected import duration for "+clip.name+": "+clip.length);
            foreach(var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var curve=AnimationUtility.GetEditorCurve(clip,binding);
                var keys=curve.keys.Where(k=>k.time<=duration+.00001f).ToArray();
                if(keys.Length==0)throw new InvalidOperationException("No retained keys: "+binding.propertyName);
                var last=keys[keys.Length-1];
                if(Mathf.Abs(last.time-duration)<.00001f){last.time=duration;keys[keys.Length-1]=last;}
                else{var list=keys.ToList();list.Add(new Keyframe(duration,curve.Evaluate(duration),0,0));keys=list.ToArray();}
                curve.keys=keys;AnimationUtility.SetEditorCurve(clip,binding,curve);
            }
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.startTime=0;settings.stopTime=duration;
            AnimationUtility.SetAnimationClipSettings(clip,settings);
            foreach(var evt in AnimationUtility.GetAnimationEvents(clip))if(evt.time>duration+.00001f)
                throw new InvalidOperationException("Animation event lies after the original runtime duration");
        }

        static string Fingerprint(AnimationClip clip, bool excludeTargetedArms)
        {
            var b = new StringBuilder();
            b.AppendLine(clip.length.ToString("R", CultureInfo.InvariantCulture));
            b.AppendLine(clip.frameRate.ToString("R", CultureInfo.InvariantCulture));
            b.AppendLine(clip.wrapMode + "|" + clip.legacy + "|" + clip.humanMotion);
            b.AppendLine(JsonUtility.ToJson(AnimationUtility.GetAnimationClipSettings(clip)));
            foreach (var evt in AnimationUtility.GetAnimationEvents(clip))
                b.AppendLine(evt.time.ToString("R",CultureInfo.InvariantCulture)+"|"+evt.functionName+"|"+evt.stringParameter
                    +"|"+evt.floatParameter.ToString("R",CultureInfo.InvariantCulture)+"|"+evt.intParameter+"|"+evt.messageOptions
                    +"|"+(evt.objectReferenceParameter==null?"null":AssetDatabase.GetAssetPath(evt.objectReferenceParameter)));
            foreach (var binding in AnimationUtility.GetCurveBindings(clip).OrderBy(x => x.path).ThenBy(x => x.propertyName))
            {
                if (excludeTargetedArms && binding.type == typeof(Animator) && binding.path == "" && ArmMuscles.Contains(binding.propertyName)) continue;
                b.AppendLine(binding.path + "|" + binding.type.FullName + "|" + binding.propertyName);
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                b.AppendLine(curve.preWrapMode + "|" + curve.postWrapMode);
                foreach (var key in curve.keys)
                    b.AppendLine(key.time.ToString("R", CultureInfo.InvariantCulture) + "|" + key.value.ToString("R", CultureInfo.InvariantCulture)
                        + "|" + key.inTangent.ToString("R", CultureInfo.InvariantCulture) + "|" + key.outTangent.ToString("R", CultureInfo.InvariantCulture)
                        + "|" + key.inWeight.ToString("R", CultureInfo.InvariantCulture) + "|" + key.outWeight.ToString("R", CultureInfo.InvariantCulture) + "|" + key.weightedMode);
            }
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip).OrderBy(x => x.path).ThenBy(x => x.propertyName))
            {
                b.AppendLine(binding.path + "|" + binding.type.FullName + "|" + binding.propertyName);
                foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                    b.AppendLine(key.time.ToString("R", CultureInfo.InvariantCulture) + "|" + (key.value == null ? "null" : AssetDatabase.GetAssetPath(key.value)));
            }
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(b.ToString())));
        }
    }
}
