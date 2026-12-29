using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using System.IO;

public static class Ship {
    // Use the same lightning mark and colours as the title screen.
    static void BuildIcon(){
        const string path="Assets/FullPower.png";
        string[] mark={"    xxx","   xxx ","  xxx  "," xxxxx ","   xx  ","  xx   "," xx    "};
        var tex=new Texture2D(256,256,TextureFormat.RGBA32,false);
        for(int y=0;y<256;y++)for(int x=0;x<256;x++){
            int u=x/4,v=(255-y)/4;
            int edge=Mathf.Min(Mathf.Min(u,63-u),Mathf.Min(v,63-v));
            int ix=(u-6)/7,iy=(v-7)/7;
            var c=new Color32(14,25,33,255);
            if(edge<3)c=new Color32(37,55,68,255);
            if(edge<1||(Mathf.Min(u,63-u)+Mathf.Min(v,63-v))<7)c=new Color32(0,0,0,0);
            if(u>=6&&v>=7&&ix<7&&iy<7&&mark[iy][ix]=='x')c=new Color32(89,231,196,255);
            tex.SetPixel(x,y,c);
        }
        tex.Apply(); File.WriteAllBytes(path,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(icon!=null){
            var icons=new Texture2D[PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Unknown).Length];
            for(int i=0;i<icons.Length;i++)icons[i]=icon;
            if(icons.Length>0)PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,icons);
        }
    }
    public static void Build() {
        string path="Assets/Startup.unity";
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene,path);
        EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(path,true)};
        PlayerSettings.companyName="Mukai";
        PlayerSettings.productName="FullPower";
        PlayerSettings.bundleVersion="1.0.0";
        PlayerSettings.defaultScreenWidth=1440;
        PlayerSettings.defaultScreenHeight=810;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.runInBackground=false;
        PlayerSettings.visibleInBackground=false;
        PlayerSettings.allowFullscreenSwitch=true;
        PlayerSettings.colorSpace=ColorSpace.Gamma;
        PlayerSettings.usePlayerLog=true;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone,ScriptingImplementation.Mono2x);
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Standalone,ManagedStrippingLevel.Disabled);
        BuildIcon();
        AssetDatabase.SaveAssets();
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Release/FullPower"));
        Directory.CreateDirectory(folder);
        var rpt=BuildPipeline.BuildPlayer(new BuildPlayerOptions {target=BuildTarget.StandaloneWindows64,scenes=new[]{path},locationPathName=Path.Combine(folder,"FullPower.exe"),options=BuildOptions.None});
        if(rpt.summary.result!=BuildResult.Succeeded) throw new System.Exception(rpt.summary.result+" errors "+rpt.summary.totalErrors);
        Debug.Log("FULLPOWER_BUILD_OK "+rpt.summary.totalSize);
    }
}
