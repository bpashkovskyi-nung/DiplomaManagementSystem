using DiplomaManagementSystem.Web.Extensions;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Extensions;

public sealed class ControllerValidationExtensionsTests
{
    [Fact]
    public async Task TryValidateFormAsync_InvalidForm_AddsErrorsToCorrespondingFields()
    {
        Controller controller = new TestController();
        bool valid = await controller.TryValidateFormAsync(new FormValidator(), new Form("", 0));

        Assert.False(valid);
        Assert.Equal("Назва обов’язкова", Assert.Single(controller.ModelState[nameof(Form.Name)]!.Errors).ErrorMessage);
        Assert.Equal("Кількість має бути додатною", Assert.Single(controller.ModelState[nameof(Form.Count)]!.Errors).ErrorMessage);
    }

    [Fact]
    public async Task TryValidateFormAsync_ValidForm_LeavesModelStateValid()
    {
        Controller controller = new TestController();
        Assert.True(await controller.TryValidateFormAsync(new FormValidator(), new Form("Тема", 1)));
        Assert.True(controller.ModelState.IsValid);
    }

    [Fact]
    public async Task TryValidateFormAsync_Cancelled_PropagatesCancellation()
    {
        Controller controller = new TestController();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.TryValidateFormAsync(new FormValidator(), new Form("Тема", 1), cancellation.Token));
        Assert.True(controller.ModelState.IsValid);
    }

    private sealed record Form(string Name, int Count);

    private sealed class TestController : Controller;

    private sealed class FormValidator : AbstractValidator<Form>
    {
        public FormValidator()
        {
            RuleFor(form => form.Name).NotEmpty().WithMessage("Назва обов’язкова");
            RuleFor(form => form.Count).GreaterThan(0).WithMessage("Кількість має бути додатною");
        }
    }
}
