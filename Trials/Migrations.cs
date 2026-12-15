using Qiyu.Core;
internal static partial class Wild
{
    internal static void Migrate(string path)
    {
        var files=Directory.GetFiles(path,"*.json");
        Check(files.Length>0,"no serialized test checkpoints");
        foreach(string file in files)
        {
            try
            {
                var before=Flock.Load(File.ReadAllText(file));
                string state=before.Save();
                var other=Flock.Load(state);
                Check(other.Save()==state,"post-migration stability");
                before.Advance(120);
                for(int j=0;j<7200;j++)other.Advance(1d/60);
                string a=before.Save(),b=other.Save();
                if(a!=b)
                {
                    int k=Enumerable.Range(0,Math.Min(a.Length,b.Length)).FirstOrDefault(j=>a[j]!=b[j]);
                    throw new InvalidOperationException($"different after migration {a.Substring(Math.Max(0,k-35),70)} vs {b.Substring(Math.Max(0,k-35),70)}");
                }
                Check(Flock.Load(before.Save()).Save()==before.Save(),"resave");
            }
            catch(Exception ex){throw new InvalidOperationException(Path.GetFileName(file),ex);}
        }
        Console.WriteLine($"{files.Length} isolated homes migrated, reloaded, continued 120 s and saved again");
    }
}
