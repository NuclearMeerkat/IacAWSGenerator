using IacAgent.Core;
using IacAgent.Host.Recording;

namespace IacAgent.Host.Tests.Recording;

public sealed class FunctionCallingTests
{
    [Fact]
    public void Label_ToolsOff_IsOffWhateverTheModel()
    {
        Assert.Equal(FunctionCalling.Off, FunctionCalling.Label(ToolPolicy.Off, 0));
    }

    [Fact]
    public void Label_ToolsOnAndCalled_IsUsed()
    {
        Assert.Equal(FunctionCalling.Used, FunctionCalling.Label(ToolPolicy.Default, 2));
    }

    /// <summary>The case the old name list got wrong: the model was "known good" and called nothing.</summary>
    [Fact]
    public void Label_ToolsOnAndNothingCalled_IsUnused()
    {
        Assert.Equal(FunctionCalling.Unused, FunctionCalling.Label(ToolPolicy.Default, 0));
    }
}
