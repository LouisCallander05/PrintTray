namespace SchoolPrint;

internal sealed class LabLog(string directory)
{
    private string FileName=>Path.Combine(directory,"operations.log");
    internal string[] Read(){
        try{using var file=File.OpenRead(FileName);
            if(file.Length>1024*1024)throw new IOException("Oversized operation log.");
            using var reader=new StreamReader(file);
            return reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(s=>s.TrimEnd('\r')).TakeLast(200).ToArray();
        }catch(FileNotFoundException){return [];}catch(DirectoryNotFoundException){return [];}
    }
    internal void Add(string message){
        Directory.CreateDirectory(directory);
        string entry=$"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}  {message}";
        entry=new string(entry.Take(1024).Select(c=>char.IsControl(c)?' ':c).ToArray());
        var entries=Read().Append(entry).TakeLast(200);
        string tmp=FileName+".tmp"; try{File.WriteAllLines(tmp,entries);File.Move(tmp,FileName,true);}finally{File.Delete(tmp);}
    }
}
