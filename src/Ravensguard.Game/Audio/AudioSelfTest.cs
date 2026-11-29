using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Content;
using Ravensguard.Game.Audio.Engine;

namespace Ravensguard.Game.Audio;

/// <summary>Headless checks of the audio engine (part of <c>--selftest</c>): the gain rules, the 48 voices, the bed, the music states, a placeholder tone as a Godot stream, and the licence manifest on disk.</summary>
public static class AudioSelfTest
{
    sealed class Null : IAudioBackend
    {
        public void PlayVoice(Voice voice, string file) { }
        public void StopVoice(int handle) { }
        public void SetLoop(string channel, string id, string file, float gain, Bus bus) { }
    }

    public static void Run(Action<bool, string> check)
    {
        try { Core(check); }
        catch (Exception ex) { check(false, "audio selftest threw: " + ex); }
    }

    static void Core(Action<bool, string> check)
    {
        check(Math.Abs(AudioMath.Falloff(4) - 0.5f) < 1e-5 && AudioMath.Falloff(41) == 0f && Math.Abs(AudioMath.Falloff(40) - 1f / 11f) < 1e-5, "AU-2 fall-off");
        check(AudioMath.OcclusionDb(2, 1) == -24f, "AU-3 occlusion");
        var events = new[]
        {
            new AudioEventDef { Id = "t.low", Priority = 10, Events = ["hit"] },
            new AudioEventDef { Id = "t.death", Priority = 22, Events = ["death"] },
        };
        var music = new[]
        {
            new MusicDef { Id = "m.calm", State = "calm", Stems = ["c1", "c2"] }, new MusicDef { Id = "m.ten", State = "tension", Stems = ["t1", "t2"] },
            new MusicDef { Id = "m.bat", State = "battle", Stems = ["b1", "b2"] },
        };
        var e = new AudioEngine(new Null(), events, [], music, (a, _) => a);
        for (int i = 0; i < 60; i++) e.Play(i % 2 == 0 ? "t.low" : "t.death", 1000 + i * 100, 0, 800);
        check(e.Voices.Active.Count == 48 && e.Voices.Active.Count(v => v.Priority == 22) == 30, "AU-1 voices: " + e.Voices.Active.Count);
        var men = Enumerable.Range(0, 30).Select(i => new Combatant(i * 500, 0, true, false)).ToList();
        e.Update(100, new AudioFrame { Listener = new Listener(0, 0, 0), Fighters = men });
        check(e.Bed.Active && e.Play("t.low", 1000, 0, 800) == null, "AU-4 bed holds back a low blow");
        var m = new MusicDirector(music, (a, _) => a);
        m.Update(100, true, false, false);
        bool t = m.State == MusicMood.Tension;
        m.Update(100, true, false, true);
        check(t && m.State == MusicMood.Battle, "AU-5 music states");
        // a placeholder tone becomes a Godot stream
        var pcm = PlaceholderTones.OneShot("combat.hit.metal", 0, 200);
        var bytes = new byte[pcm.Length * 2];
        Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
        var wav = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = PlaceholderTones.Rate, Data = bytes };
        check(wav.GetLength() > 0.15, "placeholder tone length");
        // every audio file on disk has a licence row
        string dir = ProjectSettings.GlobalizePath("res://assets/audio");
        string md = System.IO.Path.Combine(dir, "THIRD_PARTY_AUDIO.md");
        // P8-RL-1: an export has no assets folder on disk; the build ships the table next to the game, and the rows are checked without the file list (the files are in the package)
        bool exported = !System.IO.File.Exists(md);
        if (exported) md = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "THIRD_PARTY_AUDIO.md");
        check(System.IO.File.Exists(md), "THIRD_PARTY_AUDIO.md missing");
        if (System.IO.File.Exists(md))
        {
            var files = exported ? System.Linq.Enumerable.Empty<string>() : System.IO.Directory.GetFiles(dir, "*", System.IO.SearchOption.AllDirectories).Select(f => System.IO.Path.GetRelativePath(dir, f).Replace('\\', '/'));
            var problems = LicenceManifest.Validate(files, System.IO.File.ReadAllText(md));
            check(problems.Count == 0, "AU-8 licences: " + string.Join("; ", problems));
        }
    }
}
