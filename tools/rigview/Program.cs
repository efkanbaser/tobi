using System; using System.Collections.Generic; using System.IO; using System.Text.Json; using Godot;
namespace Tobi;
// Draws the side rig without the engine; see README.txt.
static class Program
{
    public static JsonSerializerOptions Opt = new(){PropertyNameCaseInsensitive=true,AllowTrailingCommas=true,Converters={new RangeValueConverter()}};
    public static RigData LoadData(string rigJson,string art){
        var d=new RigData(); using var doc=JsonDocument.Parse(File.ReadAllText(rigJson)); var r=doc.RootElement;
        d.FeetLine=r.GetProperty("feetLine").GetSingle();
        if(r.TryGetProperty("mouth",out var mo)) d.Mouth=new Vector2(mo[0].GetSingle(),mo[1].GetSingle());
        foreach(var n in System.Linq.Enumerable.Concat(RigData.JointNames,RigData.BallNames)){var e=r.GetProperty("joints").GetProperty(n); d.Joints[n]=new Vector2(e[0].GetSingle(),e[1].GetSingle());}
        var names=new List<string>(); foreach(var it in r.GetProperty("layerOrder").EnumerateArray()) names.Add(it.GetString().Replace(".png","")); d.Order=names.ToArray();
        foreach(var n in RigData.DrawOrder) d.Layers[n]=RigData.Crop(n,File.ReadAllBytes(Path.Combine(art,n+".rgba")),2048,1024);
        foreach(var n in RigData.Extras) d.Layers[n]=RigData.Crop(n,File.ReadAllBytes(Path.Combine(art,n+".rgba")),2048,1024);
        {var n=RigData.BackHead;d.Layers[n]=RigData.Crop(n,File.ReadAllBytes(Path.Combine(art,n+".rgba")),RigData.HeadPixels,RigData.HeadPixels);}
        {string fr=Path.Combine(Path.GetDirectoryName(rigJson),"..","front");d.FrontJson=File.ReadAllText(Path.Combine(fr,"front.json"));using var fd=JsonDocument.Parse(d.FrontJson);int fw=fd.RootElement.GetProperty("size")[0].GetInt32(),aw=fd.RootElement.GetProperty("armSize")[0].GetInt32();foreach(var n in RigFront.Files(d.FrontJson)){var raw=File.ReadAllBytes(Path.Combine(art,n+".rgba"));int w=n=="front_arm"?aw:fw;d.Layers[n]=RigData.Crop(n,raw,w,raw.Length/4/w);}}
        {string kb=Path.Combine(Path.GetDirectoryName(rigJson),"..","..","keyboard","keyboard.json");d.KeyboardJson=File.ReadAllText(kb);using var kd=JsonDocument.Parse(d.KeyboardJson);var sz=kd.RootElement.GetProperty("size");foreach(var n in new[]{RigData.Board,RigData.BoardDown})d.Layers[n]=RigData.Crop(n,File.ReadAllBytes(Path.Combine(art,n+".rgba")),sz[0].GetInt32(),sz[1].GetInt32());}
        for(int v=0;v<2;v++)foreach(var p in RigTurnedHead.Parts){var n=RigData.HeadLayer(v,p);d.Layers[n]=RigData.Crop(n,File.ReadAllBytes(Path.Combine(art,n+".rgba")),RigData.HeadPixels,RigData.HeadPixels);}
        d.ReadHeads(File.ReadAllText(Path.Combine(Path.GetDirectoryName(rigJson),"..","head","head.json")));
        return d;
    }
    static void Main(string[] a){
        string at=System.AppContext.BaseDirectory;while(at!=null&&!File.Exists(Path.Combine(at,"app","content","settings.json")))at=Path.GetDirectoryName(at);
        if(at==null){Console.WriteLine("app/content was not found above this program.");return;}
        if(a.Length==0){Console.WriteLine(File.ReadAllText(Path.Combine(at,"tools","rigview","README.txt")));return;}
        string root=Path.Combine(at,"app","content")+"/";
        using var doc=JsonDocument.Parse(File.ReadAllText(root+"settings.json"));
        var tuning=JsonSerializer.Deserialize<RigProtoSettings>(doc.RootElement.GetProperty("rigProto").GetRawText(),Opt);
        var rig=JsonSerializer.Deserialize<RigSettings>(doc.RootElement.GetProperty("rig").GetRawText(),Opt);
        var data=LoadData(root+"rig/side/rig.json",Path.Combine(at,"tools","rigview","bin","art"));
        new Runner(data,tuning,rig).Run(a);
    }
}
