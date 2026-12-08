using Campoverde.Domain.Common;

namespace Campoverde.Tests.Domain;

public class ResultTests
{
    [Fact]
    public void Success_has_no_error()
    {
        var result = Result.Success("ok");

        Assert.True(result.IsSuccess);
        Assert.Equal("ok", result.Value);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_blocks_access_to_value()
    {
        var result = Result.Failure<string>(Error.NotFound("Product", 1));

        Assert.True(result.IsFailure);
        Assert.Equal("Product.NotFound", result.Error.Code);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}
