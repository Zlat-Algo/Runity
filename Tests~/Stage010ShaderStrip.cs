#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

// Только для проверки логики без графики. В обычной сборке ничего не меняет.
public class Stage010ShaderStrip : IPreprocessShaders
{
    public int callbackOrder => int.MinValue;

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> данные)
    {
        if (Environment.GetCommandLineArgs().Contains("-runity-strip-shaders") &&
            shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
            данные.Clear();
    }
}
#endif
