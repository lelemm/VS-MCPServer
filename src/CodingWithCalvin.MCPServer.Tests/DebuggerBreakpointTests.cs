using System.Collections.Generic;
using System.Runtime.InteropServices;
using CodingWithCalvin.MCPServer.Services;
using CodingWithCalvin.MCPServer.Shared.Models;
using EnvDTE;
using Xunit;

namespace CodingWithCalvin.MCPServer.Tests;

public class DebuggerBreakpointTests
{
    private const string XppSource = @"xppSource://Source/Directory\AxForm_LogisticsPostalAddress.xpp";
    private const string XppFunction = "Dynamics.AX.Application.Forms.LogisticsPostalAddress.LogisticsPostalAddress.written";
    private const int XppLine = 632;
    private const int InvalidFilePosition = unchecked((int)0x8971100D);

    [Theory]
    [InlineData(@"C:/Work/Forms/../Main.cs", @"C:\Work\Main.cs")]
    [InlineData(@"//server/share/Forms/../Main.cs", @"\\server\share\Main.cs")]
    public void AddBreakpoint_NormalizesWindowsPaths(string path, string expectedPath)
    {
        var attempts = new List<(string File, int Line, string Function)>();

        var result = VisualStudioService.AddBreakpointAtLocation(
            path, 17, null, (file, line, function) => attempts.Add((file, line, function)));

        Assert.Equal(BreakpointAddResult.FileAdded, result);
        Assert.Equal((expectedPath, 17, string.Empty), Assert.Single(attempts));
    }

    [Fact]
    public void AddBreakpoint_PassesXppSourceMonikerVerbatimAndPrefersTheFilePosition()
    {
        var attempts = new List<(string File, int Line, string Function)>();

        var result = VisualStudioService.AddBreakpointAtLocation(
            XppSource, XppLine, XppFunction, (file, line, function) => attempts.Add((file, line, function)));

        Assert.Equal(BreakpointAddResult.FileAdded, result);
        Assert.Equal((XppSource, XppLine, string.Empty), Assert.Single(attempts));
    }

    [Theory]
    [InlineData(null, BreakpointAddResult.XppSourceUnavailable)]
    [InlineData(XppFunction, BreakpointAddResult.FunctionAdded)]
    public void AddBreakpoint_UsesExplicitFunctionOnlyAfterInvalidXppFilePosition(
        string? fallbackFunction,
        BreakpointAddResult expectedResult)
    {
        var attempts = new List<(string File, int Line, string Function)>();

        var result = VisualStudioService.AddBreakpointAtLocation(
            XppSource, XppLine, fallbackFunction, (file, line, function) =>
            {
                attempts.Add((file, line, function));
                if (function.Length == 0)
                {
                    throw new COMException("File position not valid for new breakpoint.", InvalidFilePosition);
                }
            });

        Assert.Equal(expectedResult, result);
        if (fallbackFunction == null)
        {
            Assert.Equal((XppSource, XppLine, string.Empty), Assert.Single(attempts));
        }
        else
        {
            Assert.Equal(
                new[] { (XppSource, XppLine, string.Empty), (string.Empty, 1, XppFunction) },
                attempts);
        }
    }

    [Theory]
    [InlineData(XppSource, XppFunction, unchecked((int)0x80004005))]
    [InlineData(@"C:\Work\Main.cs", null, InvalidFilePosition)]
    public void AddBreakpoint_PropagatesOtherDteErrors(string path, string? fallbackFunction, int hresult)
    {
        var attempts = new List<(string File, int Line, string Function)>();
        var error = new COMException("DTE rejected the breakpoint.", hresult);

        var thrown = Assert.Throws<COMException>(() => VisualStudioService.AddBreakpointAtLocation(
            path, 17, fallbackFunction, (file, line, function) =>
            {
                attempts.Add((file, line, function));
                throw error;
            }));

        Assert.Same(error, thrown);
        Assert.Equal((path, 17, string.Empty), Assert.Single(attempts));
    }

    [Fact]
    public void AddBreakpoint_PropagatesRejectionOfTheFallbackFunction()
    {
        var error = new COMException("DTE rejected the function.");

        var thrown = Assert.Throws<COMException>(() => VisualStudioService.AddBreakpointAtLocation(
            XppSource, XppLine, XppFunction, (_, _, function) =>
            {
                if (function.Length == 0)
                {
                    throw new COMException("File position not valid for new breakpoint.", InvalidFilePosition);
                }

                throw error;
            }));

        Assert.Same(error, thrown);
    }

    [Theory]
    [InlineData(XppSource, " ")]
    [InlineData(@"C:\Work\Main.cs", XppFunction)]
    public void AddBreakpoint_RejectsInapplicableFallbackBeforeCallingDte(string path, string fallbackFunction)
    {
        var result = VisualStudioService.AddBreakpointAtLocation(
            path, 17, fallbackFunction, (_, _, _) => Assert.Fail("DTE was called."));

        Assert.Equal(BreakpointAddResult.InvalidFallbackFunction, result);
    }

    [Theory]
    [InlineData(XppSource, XppSource, true)]
    [InlineData(XppSource, "xppSource://Source/Directory/AxForm_LogisticsPostalAddress.xpp", false)]
    [InlineData(XppSource, @"C:\Work\Main.cs", false)]
    [InlineData(@"C:\Work\Main.cs", XppSource, false)]
    [InlineData(null, @"C:\Work\Main.cs", false)]
    [InlineData("", @"C:\Work\Main.cs", false)]
    [InlineData(@"C:\Work\Main.cs", @"c:/work/main.cs", true)]
    public void BreakpointFilesEqual_UsesExactXppMonikersAndNormalizedWindowsPaths(
        string? candidate,
        string path,
        bool expected)
    {
        Assert.Equal(expected, VisualStudioService.BreakpointFilesEqual(candidate, path));
    }

    [Fact]
    public void ConditionTypes_MapToDteAndApiNames()
    {
        Assert.Equal(
            dbgBreakpointConditionType.dbgBreakpointConditionTypeWhenTrue,
            VisualStudioService.ToDteConditionType(BreakpointConditionType.WhenTrue));
        Assert.Equal(
            dbgBreakpointConditionType.dbgBreakpointConditionTypeWhenChanged,
            VisualStudioService.ToDteConditionType(BreakpointConditionType.WhenChanged));
        Assert.Equal(
            "whenTrue",
            VisualStudioService.GetConditionTypeName(dbgBreakpointConditionType.dbgBreakpointConditionTypeWhenTrue));
        Assert.Equal(
            "whenChanged",
            VisualStudioService.GetConditionTypeName(dbgBreakpointConditionType.dbgBreakpointConditionTypeWhenChanged));
    }

    [Fact]
    public void HitCountTypes_MapToDteAndApiNames()
    {
        Assert.Equal(dbgHitCountType.dbgHitCountTypeNone, VisualStudioService.ToDteHitCountType(BreakpointHitCountType.None));
        Assert.Equal(dbgHitCountType.dbgHitCountTypeEqual, VisualStudioService.ToDteHitCountType(BreakpointHitCountType.Equal));
        Assert.Equal(dbgHitCountType.dbgHitCountTypeGreaterOrEqual, VisualStudioService.ToDteHitCountType(BreakpointHitCountType.GreaterOrEqual));
        Assert.Equal(dbgHitCountType.dbgHitCountTypeMultiple, VisualStudioService.ToDteHitCountType(BreakpointHitCountType.Multiple));

        Assert.Equal("none", VisualStudioService.GetHitCountTypeName(dbgHitCountType.dbgHitCountTypeNone));
        Assert.Equal("equal", VisualStudioService.GetHitCountTypeName(dbgHitCountType.dbgHitCountTypeEqual));
        Assert.Equal("greaterOrEqual", VisualStudioService.GetHitCountTypeName(dbgHitCountType.dbgHitCountTypeGreaterOrEqual));
        Assert.Equal("multiple", VisualStudioService.GetHitCountTypeName(dbgHitCountType.dbgHitCountTypeMultiple));
    }

    [Theory]
    [InlineData(1, null, BreakpointHitCountType.None, true)]
    [InlineData(0, null, BreakpointHitCountType.None, false)]
    [InlineData(1, 1, BreakpointHitCountType.Equal, true)]
    [InlineData(1, 5, BreakpointHitCountType.GreaterOrEqual, true)]
    [InlineData(1, 2, BreakpointHitCountType.Multiple, true)]
    [InlineData(1, null, BreakpointHitCountType.Equal, false)]
    [InlineData(1, 0, BreakpointHitCountType.Equal, false)]
    [InlineData(1, 1, BreakpointHitCountType.None, false)]
    public void BreakpointConfiguration_ValidatesLineAndHitCount(
        int line,
        int? hitCount,
        BreakpointHitCountType hitCountType,
        bool expected)
    {
        Assert.Equal(
            expected,
            VisualStudioService.IsValidBreakpointConfiguration(line, hitCount, hitCountType));
    }
}
