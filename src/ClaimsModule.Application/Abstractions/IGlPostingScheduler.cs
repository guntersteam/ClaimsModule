namespace ClaimsModule.Application.Abstractions;

public interface IGlPostingScheduler
{
    void SchedulePosting(GlPostingRequest request);
}
