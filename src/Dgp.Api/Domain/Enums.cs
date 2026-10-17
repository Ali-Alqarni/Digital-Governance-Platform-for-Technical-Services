namespace Dgp.Api.Domain;

/// <summary>The three platform roles defined in the report (FR2).</summary>
public enum UserRole { Student, AcademicStaff, TechnicalStaff }

/// <summary>Controlled ticket lifecycle (FR8).</summary>
public enum TicketStatus { New, Assigned, InProgress, Resolved, Closed }

public enum TicketPriority { Low, Medium, High, Critical }

public enum TicketCategory { Network, Projector, LabPC, Printer, Login, Software, Facility, Other }

public enum TicketUpdateType { Created, StatusChange, Assignment, Note, Attachment, Reopened, Feedback }

/// <summary>Booking statuses (FR19).</summary>
public enum BookingStatus { Requested, Approved, Rejected, Cancelled }

/// <summary>Readiness states for facilities and assets (FR26, report 2.1.3).</summary>
public enum ReadinessStatus { Ready, Degraded, NotReady }

public enum FacilityType { ComputerLab, Classroom, LectureHall, MeetingRoom, Other }

public enum ChatbotOutcome { Open, Resolved, Escalated, Abandoned }

public enum ChatSender { User, Bot }

public enum QrEntityType { Asset, Facility }
