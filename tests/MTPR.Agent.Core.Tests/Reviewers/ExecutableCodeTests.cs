using MTPR.Agent.Core.Reviewers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class ExecutableCodeTests : UnitTest
{
    // A real coverage report lists none of these constructs; RealChangeWithoutExecutableCode_PassesIndependentReviewAndCompletion verifies it.
    [Theory]
    [InlineData("")]
    [InlineData("// only a comment")]
    [InlineData("global using System.Text;")]
    [InlineData("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"App.Tests\")]")]
    [InlineData("public enum Color { Red, Green = 5 }")]
    [InlineData("public delegate void Handler(int value);")]
    [InlineData("public interface IShape { double Area(); string Name { get; } int this[int index] { get; } event System.EventHandler Changed; }")]
    [InlineData("public interface IParser<T> { static abstract T Parse(string text); static abstract int Count { get; } }")]
    [InlineData("public interface IStaticField { static int Total; const int Max = 5; }")]
    [InlineData("public class Marker { }")]
    [InlineData("public class Derived : Marker { }")]
    [InlineData("public static class Constants { public const int Max = 5; public const string Name = \"x\"; }")]
    [InlineData("public abstract class AbstractShape { public abstract double Area(); public abstract string Name { get; } public abstract event System.EventHandler Changed; protected int count; }")]
    [InlineData("public static class Native { [System.Runtime.InteropServices.DllImport(\"libc\")] public static extern int getpid(); public static extern int Value { get; } }")]
    [InlineData("public struct PlainStruct { public int X; public int Y; }")]
    [InlineData("public partial class PartialDeclaration { partial void OnChanged(); public partial int Value { get; set; } }")]
    [InlineData("public class FieldLikeEvent { public event System.EventHandler? Changed; }")]
    [InlineData("public record EmptyRecord;")]
    [InlineData("public record struct EmptyRecordStruct;")]
    [InlineData("namespace App { public static class Outer { public enum Kind { A } public interface IInner { void M(); } public delegate int Callback(); } }")]
    [InlineData("namespace App;\n#nullable enable\n#pragma warning disable CS0169\npublic interface IShape { string? Name { get; } }")]
    public void IsDeclaredIn_ReturnsFalseWhen_SourceDeclaresNoExecutableCode(string source) =>
        ExecutableCode.IsDeclaredIn(source).Should().BeFalse();

    // Bodies, initializers, auto-implemented properties and primary constructors compile to coverable lines.
    // Invalid syntax and conditional compilation cannot be classified, so they count as executable code.
    [Theory]
    [InlineData("System.Console.WriteLine();")]
    [InlineData("public class A { public int F() { return 1; } }")]
    [InlineData("public class A { public int F() => 1; }")]
    [InlineData("public class A { public A() { } }")]
    [InlineData("public class A { static A() { } }")]
    [InlineData("public class A { ~A() { } }")]
    [InlineData("public class A { public static A operator +(A left, A right) => left; }")]
    [InlineData("public class A { public static implicit operator int(A value) => 1; }")]
    [InlineData("public class A { public int Value { get; set; } }")]
    [InlineData("public class A { public int Value { get; } = 5; }")]
    [InlineData("public class A { public int Value => 1; }")]
    [InlineData("public class A { public int Value { get { return 1; } } }")]
    [InlineData("public class A { public int Value { get => 1; } }")]
    [InlineData("public class A { public int this[int index] => index; }")]
    [InlineData("public class A { public event System.EventHandler Changed { add { } remove { } } }")]
    [InlineData("public class A { private readonly int value = 5; }")]
    [InlineData("public class A { public static readonly string Name = \"n\"; }")]
    [InlineData("public struct A { public int X = 3; public A() { } }")]
    [InlineData("public class A(int value);")]
    [InlineData("public record Point(int X, int Y);")]
    [InlineData("public interface IDefault { int F() => 1; }")]
    [InlineData("public interface IStaticAuto { static int Count { get; set; } }")]
    [InlineData("public abstract class A { public abstract int Value { get; } = 5; }")]
    [InlineData("namespace App { public class Outer { public class Inner { int F() => 1; } } }")]
    [InlineData("namespace App;\npublic class A { int F() => 1; }")]
    [InlineData("public class A { public int F( }")]
    [InlineData("#if DEBUG\npublic class A { int F() => 1; }\n#endif")]
    [InlineData("#if DEBUG\n#endif\npublic interface IShape { }")]
    public void IsDeclaredIn_ReturnsTrueWhen_SourceMayDeclareExecutableCode(string source) =>
        ExecutableCode.IsDeclaredIn(source).Should().BeTrue();
}
