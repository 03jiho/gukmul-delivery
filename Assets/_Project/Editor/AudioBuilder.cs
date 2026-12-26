using Gukmul;
using UnityEditor;
using UnityEngine;

/// <summary>소리 파일을 웹에 맞게 가져와서 GameAudio에 연결한다.</summary>
static class AudioBuilder
{
    const string Dir = PrototypeSceneBuilder.Root + "/Audio/";

    internal static GameAudio Build(GameManager gm)
    {
        var a = new GameObject("GameAudio").AddComponent<GameAudio>();
        a.gm = gm;
        a.titleMusic = Load("music_title", music: true);
        a.driveMusic = Load("music_drive", music: true);
        a.click = Load("click");
        a.accept = Load("accept");
        a.star = Load("star");
        a.delivered = Load("delivered");
        a.failed = Load("failed");
        a.violation = Load("violation");
        a.tick = Load("tick");
        a.splashes = new[] { Load("splash_1"), Load("splash_2"), Load("splash_3"), Load("splash_4") };
        a.crashes = new[] { Load("crash_1"), Load("crash_2") };
        a.bumps = new[] { Load("bump_1"), Load("bump_2") };
        return a;
    }

    static AudioClip Load(string name, bool music = false)
    {
        string path = Dir + name + ".ogg";
        var imp = (AudioImporter)AssetImporter.GetAtPath(path);
        var s = imp.defaultSampleSettings;
        var load = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        if (imp.forceToMono == music || s.loadType != load)
        {
            imp.forceToMono = !music;   // 음악만 스테레오
            imp.loadInBackground = music;
            s.loadType = load;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? 0.4f : 0.7f;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
