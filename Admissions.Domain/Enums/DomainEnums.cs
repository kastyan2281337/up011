namespace Admissions.Domain.Enums;

public enum UserRole
{
    Applicant = 0,
    Officer = 1,
    Admin = 2
}

public enum Gender
{
    Male = 0,
    Female = 1
}

public enum EducationBase
{
    Grade9 = 0,
    Grade11 = 1
}

public enum EducationForm
{
    FullTime = 0,
    PartTime = 1,
    Extramural = 2
}

public enum EducationBasis
{
    Budget = 0,
    Paid = 1
}

public enum ApplicationStatus
{
    Draft = 0,
    Submitted = 1,
    UnderReview = 2,
    NeedsCorrection = 3,
    Accepted = 4,
    Rejected = 5,
    Enrolled = 6
}

public enum EnrollmentStatus
{
    Submitted = 0, // Подано
    Accepted = 1,  // Принято
    Rejected = 2,  // Отказ
    Enrolled = 3   // Поступил
}

public enum DocumentType
{
    Passport = 0,
    Certificate = 1,
    Snils = 2,
    Medical086u = 3,
    Photo = 4,
    Other = 5
}

public enum DocumentVerificationStatus
{
    Pending = 0,
    Verified = 1,
    Rejected = 2
}

public enum DormitoryRequestStatus
{
    Pending = 0,  // На рассмотрении
    Approved = 1, // Одобрено
    Rejected = 2  // Отклонено
}
