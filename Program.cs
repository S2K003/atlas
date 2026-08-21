using System.Reflection;
var asm = typeof(Microsoft.Extensions.AI.IChatClient).Assembly;
var names = new[] { "AIFunctionFactory", "ChatClientBuilder", "ChatClientExtensions", "ChatClientBuilderChatClientExtensions", "FunctionInvok", "ChatOptions", "AIFunction", "StructuredOutput", "AITool", "ChatClientMetadata", "ChatMessage", "ChatResponse" };
foreach (var t in asm.GetExportedTypes().Where(t => names.Any(n => t.Name.Contains(n))).OrderBy(t => t.Name))
{
    Console.WriteLine($"== {t.FullName} ==");
    foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
    {
        if (m.IsSpecialName) continue;
        var gargs = m.IsGenericMethodDefinition ? "<" + string.Join(",", m.GetGenericArguments().Select(g=>g.Name)) + ">" : "";
        var ps = string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name + (p.HasDefaultValue ? "=default" : "")));
        Console.WriteLine($"  {m.ReturnType.Name} {m.Name}{gargs}({ps})");
    }
    foreach (var c in t.GetConstructors())
    {
        var ps = string.Join(", ", c.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name));
        Console.WriteLine($"  ctor({ps})");
    }
}
