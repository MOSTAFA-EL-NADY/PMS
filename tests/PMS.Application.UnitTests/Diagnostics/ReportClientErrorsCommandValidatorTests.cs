using PMS.Application.Common.Logging;
using PMS.Application.Features.Diagnostics.ReportClientErrors;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Diagnostics;

public class ReportClientErrorsCommandValidatorTests
{
    private readonly ReportClientErrorsCommandValidator _validator = new();

    private static ReportClientErrorsCommand With(params ClientErrorDto[] errors)
        => new(new ReportClientErrorsRequest { Errors = errors.ToList() });

    [Fact]
    public void AnOrdinaryReport_IsValid()
        => Assert.True(_validator.Validate(With(new ClientErrorDto { Message = "boom", Route = "/pos", Stack = "at x" })).IsValid);

    [Fact]
    public void AnEmptyReport_IsRefused() => Assert.False(_validator.Validate(With()).IsValid);

    [Fact]
    public void MoreThanOneBatch_IsRefused()
        => Assert.False(_validator.Validate(With(Enumerable.Range(0, LogLimits.ClientErrorsPerBatch + 1)
            .Select(i => new ClientErrorDto { Message = $"e{i}" }).ToArray())).IsValid);

    [Theory]
    [InlineData(nameof(ClientErrorDto.Message), LogLimits.ClientErrorMessageLength)]
    [InlineData(nameof(ClientErrorDto.Stack), LogLimits.ClientErrorStackLength)]
    [InlineData(nameof(ClientErrorDto.Route), LogLimits.ClientErrorRouteLength)]
    [InlineData(nameof(ClientErrorDto.UserAgent), LogLimits.ClientErrorUserAgentLength)]
    [InlineData(nameof(ClientErrorDto.Reference), LogLimits.ReferenceLength)]
    public void TooLongText_IsRefused(string field, int max)
    {
        var error = new ClientErrorDto { Message = "boom" };
        typeof(ClientErrorDto).GetProperty(field)!.SetValue(error, new string('x', max + 1));
        Assert.False(_validator.Validate(With(error)).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(LogLimits.ClientErrorMaxCount + 1)]
    public void AnImpossibleCount_IsRefused(int count)
        => Assert.False(_validator.Validate(With(new ClientErrorDto { Message = "boom", Count = count })).IsValid);
}

public class LogTextTests
{
    [Fact]
    public void ControlCharacters_BecomeSpaces_SoTextCantFakeALogLine()
        => Assert.Equal("one two three", LogText.Clean("one\ntwo\tthree"));

    [Fact]
    public void LineBreaks_AreReplaced_UnlessKept()
    {
        Assert.Equal("a b c", LogText.Clean("a\nb\rc"));
        Assert.Equal("a\nb c", LogText.Clean("a\nb\rc", keepLineBreaks: true));
    }

    [Fact]
    public void NullAndEmpty_StayAsTheyAre()
    {
        Assert.Null(LogText.Clean(null));
        Assert.Equal(string.Empty, LogText.Clean(string.Empty));
    }
}
