using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>
/// One pixel shader, made from the source beside this file as the game starts.
///
/// MonoGame's own way to build a shader needs a Windows program. What it makes for OpenGL is only a small file with the
/// plain text of the shader in it, though, so that file is written here instead: nothing has to be installed to build the
/// game, and what is in the source is what runs.
/// </summary>
internal sealed class Shader : IDisposable
{
    private const byte Format = 11, OpenGL = 0;
    private static readonly byte[] Mark = "MGFX"u8.ToArray();

    private readonly Effect _effect;

    /// <param name="pictures">What the shader calls each picture it reads. The first is whatever is drawn with it.</param>
    /// <param name="numbers">What it calls the numbers it is given, four to each.</param>
    private Shader(GraphicsDevice device, string name, string[] pictures, string[] numbers) => _effect = new Effect(device, Pack(name, Text(name, pictures, numbers), pictures, numbers));

    public static implicit operator Effect(Shader shader) => shader._effect;

    public Vector4 this[string number] { set => _effect.Parameters[number].SetValue(value); }

    public void Show(string picture, Texture2D what) => _effect.Parameters[picture].SetValue(what);

    /// <summary>Makes a shader and has it draw one pixel, since nothing is known of whether a computer can run it until then. Null if it can't.</summary>
    public static Shader? TryMake(GraphicsDevice device, SpriteBatch batch, string name, string[] pictures, string[] numbers)
    {
        Shader? made = null;
        try
        {
            using var to = new RenderTarget2D(device, 1, 1);
            using var from = new Texture2D(device, 1, 1);
            made = new Shader(device, name, pictures, numbers);
            foreach (var picture in pictures[1..]) made.Show(picture, from);
            device.SetRenderTarget(to);
            batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, effect: made);
            try { batch.Draw(from, Vector2.Zero, Color.White); }
            finally { batch.End(); }
            return made;
        }
        // It says what is wrong in whatever way the driver does. The game is as good to play without, if not to look at.
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"This computer can't run the {name} shader: {e.Message}");
            made?.Dispose();
            return null;
        }
        finally { device.SetRenderTarget(null); }
    }

    public void Dispose() => _effect.Dispose();

    /// <summary>The source, after what every one of them starts with.</summary>
    private static string Text(string name, string[] pictures, string[] numbers)
    {
        var text = new StringBuilder("#ifdef GL_ES\nprecision highp float;\nprecision mediump int;\n#endif\n");
        foreach (var picture in pictures) text.Append($"uniform sampler2D {picture};\n");
        text.Append($"uniform vec4 ps_uniforms_vec4[{numbers.Length}];\n");
        for (var n = 0; n < numbers.Length; n++) text.Append($"#define {numbers[n]} ps_uniforms_vec4[{n}]\n");
        // What MonoGame's vertex shader calls the ink and the place on the picture.
        text.Append("varying vec4 vFrontColor;\nvarying vec4 vTexCoord0;\n#define ink vFrontColor\n#define uv vTexCoord0.xy\n");
        return text.Append(Read("noise")).Append(Read(name)).ToString();
    }

    private static string Read(string name)
    {
        using var from = typeof(Shader).Assembly.GetManifestResourceStream($"{name}.glsl") ?? throw new InvalidOperationException($"{name}.glsl is missing from the build.");
        using var reader = new StreamReader(from);
        return reader.ReadToEnd();
    }

    private static byte[] Pack(string name, string text, string[] pictures, string[] numbers)
    {
        using var file = new MemoryStream();
        using var w = new BinaryWriter(file);
        w.Write(Mark);
        w.Write(Format);
        w.Write(OpenGL);
        w.Write(Key(text)); // MonoGame makes one of each, and knows them by this.

        w.Write(1);
        w.Write("ps_uniforms_vec4");
        w.Write((short)(16 * numbers.Length));
        w.Write(numbers.Length);
        for (var n = 0; n < numbers.Length; n++)
        {
            w.Write(n);
            w.Write((ushort)(16 * n));
        }

        w.Write(1);
        w.Write(false); // Not a vertex shader.
        w.Write($"{name}.glsl");
        w.Write("main");
        var source = Encoding.ASCII.GetBytes(text);
        w.Write(source.Length);
        w.Write(source);
        w.Write((byte)pictures.Length);
        for (var n = 0; n < pictures.Length; n++)
        {
            w.Write((byte)0); // Two dimensions.
            w.Write((byte)n);
            w.Write((byte)n);
            w.Write(false);
            w.Write(pictures[n]);
            w.Write((byte)(numbers.Length + n));
        }
        w.Write((byte)1);
        w.Write((byte)0);
        w.Write((byte)0);

        w.Write(numbers.Length + pictures.Length);
        foreach (var number in numbers) Parameter(EffectParameterClass.Vector, EffectParameterType.Single, number, 4);
        foreach (var picture in pictures) Parameter(EffectParameterClass.Object, EffectParameterType.Texture2D, picture, 0);

        w.Write(1);
        w.Write(name);
        w.Write(0);
        w.Write(1);
        w.Write("");
        w.Write(0);
        w.Write(-1); // The vertex shader is whatever SpriteBatch has.
        w.Write(0);
        w.Write(false);
        w.Write(false);
        w.Write(false);
        w.Write(Mark);
        return file.ToArray();

        void Parameter(EffectParameterClass kind, EffectParameterType type, string called, byte across)
        {
            w.Write((byte)kind);
            w.Write((byte)type);
            w.Write(called);
            w.Write("");
            w.Write(0);
            w.Write((byte)(across > 0 ? 1 : 0));
            w.Write(across);
            w.Write(0);
            w.Write(0);
            for (var n = 0; n < across; n++) w.Write(0f);
        }
    }

    private static int Key(string text)
    {
        var key = 2166136261u;
        foreach (var letter in text) key = unchecked((key ^ letter) * 16777619);
        return unchecked((int)key);
    }
}
