using DiplomaManagementSystem.Domain.Enums;

using Microsoft.AspNetCore.Mvc.Rendering;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class LocalizedSelectListTests
{
    [Fact]
    public void CheckpointOutcomes_ExposeLocalizedLabelsAndStableValues()
    {
        List<SelectListItem> items = CheckpointOutcomeSelectList.Build();
        Assert.Equal(Enum.GetValues<CheckpointOutcome>().Length, items.Count);
        foreach (CheckpointOutcome outcome in Enum.GetValues<CheckpointOutcome>())
        {
            SelectListItem item = Assert.Single(items, entry => entry.Value == outcome.ToString());
            Assert.Equal(UkrainianDisplay.FormatCheckpointOutcome(outcome), item.Text);
            Assert.False(string.IsNullOrWhiteSpace(item.Text));
            Assert.False(item.Selected);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnumOptions_SelectOnlyRequestedValue(bool select)
    {
        CheckpointOutcome? selected = select ? Enum.GetValues<CheckpointOutcome>()[0] : null;
        List<SelectListItem> items = EnumHtmlExtensions.GetLocalizedEnumSelectList<CheckpointOutcome>(null!, selected).ToList();
        Assert.Equal(select ? 1 : 0, items.Count(item => item.Selected));
        Assert.All(items, item =>
        {
            CheckpointOutcome value = Enum.Parse<CheckpointOutcome>(item.Value!);
            Assert.Equal(UkrainianDisplay.FormatEnum(value), item.Text);
            Assert.Equal(selected == value, item.Selected);
        });
    }
}
