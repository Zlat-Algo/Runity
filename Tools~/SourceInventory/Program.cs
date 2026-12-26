using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args.Length != 2) throw new ArgumentException("SourceInventory <package-root> <output-json>");
string root = Path.GetFullPath(args[0]);
var types = new Dictionary<string, Dictionary<string, object?>>();
var members = new Dictionary<string, Dictionary<string, Dictionary<string, object?>>>();
var diagnostics = new List<object>();
var disabled = new List<object>();
var sourceHashes = new SortedDictionary<string, string>(StringComparer.Ordinal);

foreach (string folder in new[] { "Runtime", "Editor" })
foreach (string file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
{
    string source = Path.GetRelativePath(root, file).Replace('\\', '/');
    string text = File.ReadAllText(file);
    sourceHashes[source] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
    string[] lines = text.Split('\n');
    var conditions = new string[lines.Length];
    var stack = new List<(List<string> previous, string current)>();
    for (int i = 0; i < lines.Length; i++)
    {
        string line = lines[i].Trim();
        if (line.StartsWith("#if ")) stack.Add((new(), line[4..].Trim()));
        else if ((line.StartsWith("#elif ") || line == "#else") && stack.Count > 0)
        {
            var branch = stack[^1];
            branch.previous.Add(branch.current);
            stack[^1] = (branch.previous, line == "#else" ? "true" : line[6..].Trim());
        }
        else if (line == "#endif" && stack.Count > 0) stack.RemoveAt(stack.Count - 1);
        conditions[i] = string.Join(" && ", stack.Select(b => b.previous.Count == 0 ? "(" + b.current + ")" :
            "!(" + string.Join(" || ", b.previous) + ") && (" + b.current + ")"));
    }
    // Both common Unity compilation contexts are parsed without loading project code.
    foreach (bool editor in new[] { false, true })
    {
        var symbols = editor ? new[] { "UNITY_EDITOR", "UNITY_EDITOR_WIN" } : Array.Empty<string>();
        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: symbols), source);
        var syntax = tree.GetRoot();
        foreach (var d in tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
            diagnostics.Add(new { source, editor, message = d.ToString() });
        foreach (var trivia in syntax.DescendantTrivia().Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia)))
            if (!editor) disabled.Add(new { source, line = tree.GetLineSpan(trivia.Span).StartLinePosition.Line + 1, length = trivia.Span.Length });
        foreach (var type in syntax.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            string key = source + ":" + type.SpanStart;
            int Line(SyntaxNode n) => tree.GetLineSpan(n.Span).StartLinePosition.Line + 1;
            string[] Attr(SyntaxList<AttributeListSyntax> attrs) => attrs.Select(a => a.ToString()).ToArray();
            string[] Docs(SyntaxNode n) => n.GetLeadingTrivia().Where(t =>
                t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                .Select(t => t.ToFullString().Trim()).ToArray();
            if (!types.ContainsKey(key))
            {
                string ns = string.Join(".", type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));
                string nested = string.Join(".", type.Ancestors().OfType<TypeDeclarationSyntax>().Reverse().Select(n => n.Identifier.ValueText));
                string full = string.Join(".", new[] { ns, nested, type.Identifier.ValueText }.Where(s => s.Length > 0));
                types[key] = new() {
                    ["name"] = type.Identifier.ValueText, ["fullName"] = full, ["source"] = source,
                    ["line"] = Line(type), ["kind"] = type.Keyword.ValueText,
                    ["bases"] = type.BaseList?.Types.Select(b => b.Type.ToString()).ToArray() ?? [],
                    ["modifiers"] = type.Modifiers.Select(m => m.ValueText).ToArray(),
                    ["typeParameters"] = type.TypeParameterList?.ToString(),
                    ["constraints"] = type.ConstraintClauses.Select(c => c.ToString()).ToArray(),
                    ["attributes"] = Attr(type.AttributeLists), ["docs"] = Docs(type),
                    ["condition"] = conditions[Line(type)-1]
                };
                members[key] = new();
            }
            void Add(SyntaxNode node, string name, string kind, string? valueType, SyntaxTokenList mods,
                SyntaxList<AttributeListSyntax> attrs, object? parameters = null, string? initializer = null,
                string? accessors = null, SyntaxNode? body = null)
            {
                string id = node.SpanStart + ":" + name + ":" + kind;
                if (members[key].ContainsKey(id)) return;
                var calls = body?.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
                    .Select(n => n.Expression.ToString()).Distinct().ToArray() ?? [];
                var assignments = body?.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>()
                    .Select(n => new { expression = n.ToString(), line = Line(n) }).ToArray();
                members[key][id] = new() {
                    ["name"] = name, ["kind"] = kind, ["type"] = valueType, ["source"] = source,
                    ["modifiers"] = mods.Select(m => m.ValueText).ToArray(),
                    ["attributes"] = Attr(attrs), ["docs"] = Docs(node), ["line"] = Line(node),
                    ["condition"] = conditions[Line(node)-1], ["parameters"] = parameters,
                    ["initializer"] = initializer, ["accessors"] = accessors, ["calls"] = calls,
                    ["assignments"] = assignments,
                    ["constraints"] = node is MethodDeclarationSyntax method
                        ? method.ConstraintClauses.Select(c => c.ToString()).ToArray() : []
                };
            }
            object Params(ParameterListSyntax? list) => list?.Parameters.Select(p => new {
                name = p.Identifier.ValueText, type = p.Type?.ToString(),
                modifiers = p.Modifiers.Select(m => m.ValueText).ToArray(), defaultValue = p.Default?.Value.ToString(),
                attributes = Attr(p.AttributeLists)
            }).ToArray() ?? [];
            foreach (var member in type.Members)
            switch (member)
            {
                case FieldDeclarationSyntax f:
                    foreach (var v in f.Declaration.Variables)
                        Add(f, v.Identifier.ValueText, "field", f.Declaration.Type.ToString(), f.Modifiers, f.AttributeLists,
                            initializer: v.Initializer?.Value.ToString());
                    break;
                case EventFieldDeclarationSyntax e:
                    foreach (var v in e.Declaration.Variables)
                        Add(e, v.Identifier.ValueText, "event", e.Declaration.Type.ToString(), e.Modifiers, e.AttributeLists,
                            initializer: v.Initializer?.Value.ToString());
                    break;
                case PropertyDeclarationSyntax p:
                    Add(p, p.Identifier.ValueText, "property", p.Type.ToString(), p.Modifiers, p.AttributeLists,
                        initializer: p.Initializer?.Value.ToString(),
                        accessors: p.AccessorList == null ? "=>" : string.Join(", ", p.AccessorList.Accessors.Select(a => a.Modifiers.ToString() + " " + a.Keyword.ValueText).Select(s => s.Trim())),
                        body: (SyntaxNode?)p.ExpressionBody ?? p.AccessorList);
                    break;
                case MethodDeclarationSyntax m:
                    Add(m, m.Identifier.ValueText, "method", m.ReturnType.ToString(), m.Modifiers, m.AttributeLists,
                        Params(m.ParameterList), accessors: m.TypeParameterList?.ToString(),
                        body: (SyntaxNode?)m.Body ?? m.ExpressionBody);
                    break;
                case ConstructorDeclarationSyntax c:
                    Add(c, c.Identifier.ValueText, "constructor", null, c.Modifiers, c.AttributeLists,
                        Params(c.ParameterList), initializer: c.Initializer?.ToString(), body: (SyntaxNode?)c.Body ?? c.ExpressionBody);
                    break;
                case EventDeclarationSyntax e:
                    Add(e, e.Identifier.ValueText, "event", e.Type.ToString(), e.Modifiers, e.AttributeLists,
                        body: e.AccessorList);
                    break;
            }
        }
    }
}
foreach (var entry in types) entry.Value["members"] = members[entry.Key].Values;
File.WriteAllText(args[1], JsonSerializer.Serialize(new { types = types.Values, diagnostics, disabled, sourceHashes }, new JsonSerializerOptions { WriteIndented = false }));
