namespace SchoolPrint;

internal static class LayoutDiff
{
    internal static List<string> Compare<K,V>(Dictionary<K,V> before,Dictionary<K,V> after,Func<K,string> identify) where K:class where V:class {
        var changes=new List<string>();
        foreach(var key in before.Keys.Union(after.Keys,before.Comparer)){
            before.TryGetValue(key,out var was);after.TryGetValue(key,out var now);
            if(!Equals(was,now))changes.Add($"{identify(key)}: {was?.ToString()??"not visible"} -> {now?.ToString()??"not visible"}");
        }
        return changes;
    }
}