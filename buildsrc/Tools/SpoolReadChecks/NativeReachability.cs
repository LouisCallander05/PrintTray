using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;

// Audit direct IL calls and delegate method references in this helper's assembly.
// Scope is first-party IL, not an analysis of framework internals or OS behavior.
internal static class NativeReachability {
    static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields()
        .Where(f => f.FieldType == typeof(OpCode)).Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(op => op.Value);

    internal static HashSet<string> Imports(MethodBase root) {
        var found = new HashSet<string>(); var visited = new HashSet<MethodBase>();
        var todo = new Stack<MethodBase>(); todo.Push(root);
        while (todo.TryPop(out var method)) {
            if (method.Module != root.Module || !visited.Add(method)) continue;
            if (method.GetCustomAttribute<DllImportAttribute>() is {} imp) {
                found.Add(imp.Value + "!" + imp.EntryPoint); continue;
            }
            var bytes = method.GetMethodBody()?.GetILAsByteArray() ?? [];
            using var il = new BinaryReader(new MemoryStream(bytes));
            while (il.BaseStream.Position < bytes.Length) {
                short op = il.ReadByte(); if (op == 0xfe) op = (short)(0xfe00 + il.ReadByte());
                var kind = Codes[op].OperandType;
                if (kind == OperandType.InlineMethod) {
                    var target = method.Module.ResolveMethod(il.ReadInt32(), method.DeclaringType?.GetGenericArguments(),
                        method.IsGenericMethod ? method.GetGenericArguments() : null)!;
                    todo.Push(target); continue;
                }
                int width = kind switch {
                    OperandType.InlineNone => 0,
                    OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                    OperandType.InlineVar => 2,
                    OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineI or
                        OperandType.InlineSig or OperandType.InlineString or OperandType.InlineTok or
                        OperandType.InlineType or OperandType.ShortInlineR => 4,
                    OperandType.InlineI8 or OperandType.InlineR => 8,
                    OperandType.InlineSwitch => checked(4 * il.ReadInt32()),
                    _ => throw new InvalidDataException("Unexpected IL operand")
                };
                il.BaseStream.Position += width;
            }
        }
        return found;
    }
}
