using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>웹 빌드. 결과는 Builds/Web. 배치 모드: -buildTarget WebGL -executeMethod WebBuild.Build</summary>
public static class WebBuild
{
    [MenuItem("국물배달/웹 빌드")]
    public static void Build()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        // 압축 헤더를 못 보내는 서버(간단한 로컬 서버, GitHub Pages)에서도 열리게 한다
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.template = "PROJECT:Gukmul";
        // 파일 이름에 내용의 해시를 넣어서, 새로 올렸을 때 브라우저가 옛날 파일을 쓰지 않게 한다
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Project/Scenes/Town.unity" },
            locationPathName = "Builds/Web",
            target = BuildTarget.WebGL,
        });
        var s = report.summary;
        Debug.Log($"[WEB] {s.result} 오류 {s.totalErrors} 크기 {s.totalSize / 1048576f:0.0}MB 시간 {s.totalTime.TotalSeconds:0}초");
        if (s.result != BuildResult.Succeeded) throw new BuildFailedException("웹 빌드 실패");
    }
}
