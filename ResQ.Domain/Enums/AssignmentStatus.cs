namespace ResQ.Domain.Enums;

// The steps of a team assignment.
public enum AssignmentStatus
{
    Assigned = 1,      // admin assigned the team
    Acknowledged = 2,  // team confirmed it received the task
    InProgress = 3,    // team is working on it
    Completed = 4      // team finished
}
