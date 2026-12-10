# Mobil API uç nokta ve alan referansı

[Entegrasyon kılavuzuna dön](mobil-api-kilavuzu.md)

Yollar host köküne göredir. Süslü parantez içindeki değeri ilgili kimlikle değiştir. Sorgu ve başlık girdilerinde tür ile varsa varsayılan değer gösterilir. Gövde ve başarı sütunundaki tiplerin alanları aşağıdaki **Veri sözlüğü** bölümündedir. Başarı tipi JSON zarfının içindeki `value` alanını ifade eder. Erişim sütunu HTTP katmanının asgari şartıdır. Kaynak sahipliği ve çalışan izinleri ayrıca denetlenebilir. Bildirilen HTTP kodları controller üzerindeki yanıt bildirimleridir. Middleware ve işleyiciler ek hatalar üretebilir. Son sütun controller tarafından yol, başlık veya oturumdan atanan alanları gösterir.

## Address

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/Address/cities` | JWT | `onlyActive bool? = null` | — | `List<CityDto>` | 200, 404 | — |
| `GET /api/Address/districts/{cityId}` | JWT | `onlyActive bool? = null` | — | `List<DistrictDto>` | 200, 404 | — |
| `GET /api/Address/localities/{districtId}` | JWT | `onlyActive bool? = null` | — | `List<LocalityDto>` | 200, 404 | — |
| `GET /api/Address/districts/{districtId}/neighborhoods` | JWT | `onlyActive bool? = null` | — | `List<NeighborhoodDto>` | 200, 404 | — |
| `GET /api/Address/neighborhoods/{localityId}` | JWT | `onlyActive bool? = null` | — | `List<NeighborhoodDto>` | 200, 404 | — |

## AppointmentHistory

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/AppointmentHistory/appointment/{appointmentId}` | JWT | — | — | `List<AppointmentHistoryDto>` | 200, 404 | — |
| `GET /api/AppointmentHistory/business/{businessId}` | BusinessOwner / Admin / SuperAdmin | `startDate DateTime? = null`, `endDate DateTime? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<AppointmentHistoryDto>` | 200, 404 | — |

## Appointments

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Appointments` | JWT | `Başlık Idempotency-Key string? = null` | `CreateAppointmentCommand` | `Guid` | 200, 400, 401 | idempotencyKey, requesterId |
| `POST /api/Appointments/cancel` | JWT | — | `CancelAppointmentCommand` | `Guid` | 200, 400 | userId |
| `POST /api/Appointments/no-show` | JWT | — | `MarkAppointmentNoShowCommand` | `Guid` | 200, 400, 401 | userId |
| `POST /api/Appointments/confirm` | JWT | — | `ConfirmAppointmentCommand` | `Guid` | 200, 400 | — |
| `POST /api/Appointments/complete` | JWT | — | `CompleteAppointmentCommand` | `Guid` | 200, 400 | — |
| `POST /api/Appointments/reschedule` | JWT | — | `RescheduleAppointmentCommand` | `Guid` | 200, 400 | userId |
| `GET /api/Appointments/{id}` | JWT | — | — | `AppointmentDto` | 200, 404 | — |
| `GET /api/Appointments/business/{businessId}` | JWT | `employeeId Guid? = null`, `startDate DateTime? = null`, `endDate DateTime? = null`, `status string? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<AppointmentDto>` | 200, 404 | — |
| `GET /api/Appointments/user/{userId}` | JWT | `startDate DateTime? = null`, `endDate DateTime? = null`, `status string? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<AppointmentDto>` | 200, 404 | — |
| `GET /api/Appointments/available-slots` | Açık | `businessId Guid`, `employeeId Guid`, `serviceId Guid`, `date DateTime` | — | `List<AvailableSlotDto>` | 200, 400 | — |

## Auth

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Auth/register` | Açık | — | `RegisterUserCommand` | `Guid` | 200, 400 | — |
| `POST /api/Auth/login` | Açık | — | `LoginCommand` | `LoginResponse` | 200, 401 | — |
| `POST /api/Auth/refresh-token` | Açık | — | `RefreshTokenCommand` | `RefreshTokenResponse` | 200, 401 | — |
| `GET /api/Auth/verify-email` | Açık | `token string` | — | `bool` | 200, 400 | — |
| `POST /api/Auth/verify-email` | Açık | — | `VerifyEmailTokenCommand` | `bool` | 200, 400 | — |
| `POST /api/Auth/resend-verification` | Açık | — | `ResendVerificationEmailCommand` | `bool` | 200, 400, 429 | — |
| `POST /api/Auth/verify-phone` | Açık | — | `VerifyPhoneOtpCommand` | `Guid` | 200, 400 | — |
| `POST /api/Auth/resend-phone-code` | Açık | — | `ResendPhoneOtpCommand` | `bool` | 200, 400, 429 | — |

## Autocomplete

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/Autocomplete` | Açık | `type string`, `q string`, `parentId string? = null`, `limit int = 10` | — | `List<AutocompleteItemDto>` | 200, 400 | — |

## Blacklist

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Blacklist` | JWT | — | `AddToBlacklistCommand` | `Guid` | 200, 400 | requesterId |
| `GET /api/Blacklist/business/{businessId}` | JWT | `includeRemoved bool = false`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<BlacklistEntryDto>` | 200, 404 | — |
| `POST /api/Blacklist/{id}/remove` | JWT | — | `RemoveFromBlacklistCommand` | `Guid` | 200, 400 | blacklistEntryId, requesterId |

## BusinessCategory

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/BusinessCategory` | Açık | `onlyActive bool? = null` | — | `List<BusinessCategoryDto>` | 200, 404 | — |
| `GET /api/BusinessCategory/{id}` | Açık | — | — | `BusinessCategoryDto` | 200, 404 | — |
| `GET /api/BusinessCategory/{id}/subcategories` | Açık | — | — | `List<BusinessCategoryDto>` | 200, 404 | — |
| `POST /api/BusinessCategory` | Admin / SuperAdmin | — | `CreateCategoryCommand` | `Guid` | 200, 400 | — |
| `PUT /api/BusinessCategory` | Admin / SuperAdmin | — | `UpdateCategoryCommand` | `Guid` | 200, 400 | — |
| `DELETE /api/BusinessCategory/{id}` | Admin / SuperAdmin | — | `DeleteCategoryCommand` | `Guid` | 200, 400 | categoryId |

## Business

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Business` | JWT | — | `CreateBusinessCommand` | `Guid` | 200, 400 | ownerId |
| `PUT /api/Business` | JWT | — | `UpdateBusinessCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Business/{id}/activate` | JWT | — | `ActivateBusinessCommand` | `Guid` | 200, 400 | activatedBy, businessId, ownerId |
| `POST /api/Business/{id}/deactivate` | JWT | — | `DeactivateBusinessCommand` | `Guid` | 200, 400 | businessId, deactivatedBy, ownerId |
| `POST /api/Business/{id}/cancel-closure` | JWT | — | `CancelClosureRequestCommand?` | `Guid` | 200, 400 | businessId, cancelledBy, ownerId |
| `GET /api/Business/{id}` | JWT | — | — | `BusinessDetailDto` | 200, 404 | — |
| `GET /api/Business/owner/{ownerId}` | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<BusinessDto>` | 200, 403, 404 | — |
| `GET /api/Business/search` | Açık | `categoryId Guid? = null`, `city string? = null`, `cityId int? = null`, `districtId int? = null`, `localityId int? = null`, `neighborhoodId int? = null`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<BusinessDto>` | 200, 400 | — |
| `GET /api/Business/search-by-service` | Açık | `searchTerm string? = null`, `serviceCategoryId Guid? = null`, `serviceSearchTerm string? = null`, `businessCategoryId Guid? = null`, `cityId int? = null`, `districtId int? = null`, `localityId int? = null`, `neighborhoodId int? = null`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<BusinessDto>` | 200, 400 | — |

## BusinessSpecialClosure

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/business-special-closures/business/{businessId}` | JWT | `fromDate DateTime?`, `toDate DateTime?` | — | `List<BusinessSpecialClosureDto>` | 200, 400 | — |
| `POST /api/business-special-closures` | JWT | — | `CreateBusinessSpecialClosureCommand` | `Guid` | 200, 400 | — |
| `PUT /api/business-special-closures/{id}` | JWT | — | `UpdateBusinessSpecialClosureCommand` | `Guid` | 200, 400 | id |
| `DELETE /api/business-special-closures/{id}` | JWT | — | — | `Guid` | 200, 400 | — |

## Campaign

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Campaign/create` | JWT | — | `CreateCampaignCommand` | `Guid` | 200, 400 | — |
| `POST /api/Campaign/spend` | JWT | — | `RecordCampaignSpendCommand` | `Guid` | 200, 400 | — |
| `POST /api/Campaign/attribute` | JWT | — | `AttributeAppointmentCommand` | `Guid` | 200, 400 | — |
| `GET /api/Campaign/roi/{campaignId}` | JWT | `fromDate DateTime?`, `toDate DateTime?` | — | `CampaignRoiDto` | 200, 404 | — |

## Cash

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Cash/register` | JWT | — | `CreateCashRegisterCommand` | `Guid` | 200, 400 | — |
| `POST /api/Cash/open` | JWT | — | `OpenCashSessionCommand` | `Guid` | 200, 400 | — |
| `POST /api/Cash/close` | JWT | — | `CloseCashSessionCommand` | `CashSessionCloseResult` | 200, 400 | — |
| `POST /api/Cash/movement` | JWT | — | `AddCashMovementCommand` | `Guid` | 200, 400 | — |
| `POST /api/Cash/register/{id}/deactivate` | JWT | — | — | `Guid` | 200, 400 | — |
| `POST /api/Cash/register/{id}/activate` | JWT | — | — | `Guid` | 200, 400 | — |

## Commission

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Commission/rule` | JWT | — | `CreateCommissionRuleCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Commission/accrue` | JWT | — | `AccrueCommissionCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Commission/reverse` | JWT | — | `ReverseCommissionAccrualCommand` | `Guid` | 200, 400 | ownerId |

## Consent

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Consent/set` | JWT | — | `SetCommunicationConsentCommand` | `Guid` | 200, 400 | — |
| `GET /api/Consent/can-contact` | JWT | `businessId Guid`, `customerId Guid`, `channel EnumConsentChannel`, `purpose EnumConsentPurpose` | — | `bool` | 200, 400 | — |

## Employees

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/businesses/{businessId}/employees` | JWT | — | `CreateEmployeeCommand` | `Guid` | 200, 400 | businessId, ownerId |
| `PUT /api/businesses/{businessId}/employees/{employeeId}` | JWT | — | `UpdateEmployeeCommand` | `Guid` | 200, 400 | businessId, employeeId, ownerId |
| `GET /api/businesses/{businessId}/employees` | JWT | `isActive bool? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<EmployeeDto>` | 200, 404 | — |
| `GET /api/businesses/{businessId}/employees/available` | JWT | `serviceId Guid? = null`, `appointmentDate DateTime? = null` | — | `List<EmployeeDto>` | 200, 404 | — |
| `PUT /api/businesses/{businessId}/employees/{employeeId}/permissions` | JWT | — | `EmployeePermissionsRequest` | `Guid` | 200, 400, 403 | — |
| `GET /api/employees/{id}` | JWT | — | — | `EmployeeDto` | 200, 404 | — |
| `POST /api/employees/{id}/activate` | JWT | — | `ActivateEmployeeCommand` | `Guid` | 200, 400 | employeeId, ownerId |
| `POST /api/employees/{id}/deactivate` | JWT | — | `DeactivateEmployeeCommand` | `Guid` | 200, 400 | employeeId, ownerId |
| `GET /api/employees/{id}/permissions` | JWT | — | — | `EmployeePermissionsDto` | 200, 403, 404 | — |
| `GET /api/employees/{id}/working-hours` | JWT | — | — | `List<EmployeeWorkingHourDto>` | 200, 404 | — |
| `PUT /api/employees/{id}/working-hours` | JWT | — | `List<EmployeeWorkingHourInput>` | `Guid` | 200, 400 | — |
| `GET /api/employees/{employeeId}/services` | JWT | — | — | `List<ServiceDto>` | 200, 403, 404 | — |
| `PUT /api/employees/{employeeId}/services` | JWT | — | `UpdateEmployeeServicesRequest` | `List<Guid>` | 200, 400, 403, 404 | — |
| `POST /api/employees/{id}/account` | JWT | — | `LinkEmployeeAccountRequest` | `Guid` | 200, 400 | — |
| `GET /api/employees/{id}/account` | JWT | — | — | `EmployeeAccountDto` | 200, 404 | — |
| `PUT /api/employees/{id}/account` | JWT | — | `UpdateEmployeeAccountRequest?` | `Guid` | 200, 400 | — |
| `DELETE /api/employees/{id}/account` | JWT | — | — | `Guid` | 200, 400 | — |
| `POST /api/employees/{employeeId}/leaves` | JWT | — | `EmployeeLeaveRequest` | `Guid` | 200, 400 | — |
| `GET /api/employees/{employeeId}/leaves` | JWT | `startDate DateTime? = null`, `endDate DateTime? = null`, `status EnumTimeOffStatus? = null` | — | `List<EmployeeTimeOffDto>` | 200, 400 | — |
| `GET /api/employees/{employeeId}/leaves/{leaveId}` | JWT | — | — | `EmployeeTimeOffDto` | 200, 404 | — |
| `PUT /api/employees/{employeeId}/leaves/{leaveId}` | JWT | — | `EmployeeLeaveRequest` | `Guid` | 200, 400 | — |
| `DELETE /api/employees/{employeeId}/leaves/{leaveId}` | JWT | — | — | `Guid` | 200, 400 | — |
| `POST /api/employees/{employeeId}/leaves/{leaveId}/approve` | JWT | — | — | `Guid` | 200, 400, 403 | — |
| `POST /api/employees/{employeeId}/leaves/{leaveId}/reject` | JWT | — | — | `Guid` | 200, 400, 403 | — |
| `POST /api/employees/{employeeId}/leaves/{leaveId}/cancel` | JWT | — | — | `Guid` | 200, 400 | — |
| `GET /api/employees/{employeeId}/special-working-hours` | JWT | `startDate DateTime? = null`, `endDate DateTime? = null` | — | `List<EmployeeSpecialWorkingHourDto>` | 200, 400 | — |
| `POST /api/employees/{employeeId}/special-working-hours` | JWT | — | `EmployeeSpecialWorkingHourInput` | `Guid` | 200, 400 | — |
| `PUT /api/employees/{employeeId}/special-working-hours/{specialWorkingHourId}` | JWT | — | `EmployeeSpecialWorkingHourInput` | `Guid` | 200, 400 | — |
| `DELETE /api/employees/{employeeId}/special-working-hours/{specialWorkingHourId}` | JWT | — | — | `Guid` | 200, 400 | — |
| `GET /api/businesses/{businessId}/special-working-hours` | JWT | `startDate DateTime? = null`, `endDate DateTime? = null` | — | `List<BusinessSpecialWorkingHourDto>` | 200, 403 | — |
| `POST /api/businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/approve` | JWT | — | — | `Guid` | 200, 400, 403 | — |
| `POST /api/businesses/{businessId}/employees/{employeeId}/special-working-hours/{specialWorkingHourId}/reject` | JWT | — | `SpecialWorkingHourDecisionRequest?` | `Guid` | 200, 400, 403 | — |

## Favorite

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/Favorite/user/{userId}` | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<FavoriteDto>` | 200, 404 | — |
| `GET /api/Favorite/check` | JWT | `userId Guid`, `businessId Guid` | — | `bool` | 200, 404 | — |
| `POST /api/Favorite` | JWT | — | `AddFavoriteCommand` | `Guid` | 200, 400 | userId |
| `DELETE /api/Favorite` | JWT | — | `RemoveFavoriteCommand` | `Guid` | 200, 400 | userId |

## Import

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Import/create` | JWT | — | `CreateImportJobCommand` | `Guid` | 200, 400 | — |
| `POST /api/Import/execute` | JWT | — | `ExecuteImportJobCommand` | `Guid` | 200, 400 | — |
| `GET /api/Import/result/{importJobId}` | JWT | — | — | `ImportJobResultDto` | 200, 404 | — |

## Notification

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/Notification/user/{userId}` | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<NotificationDto>` | 200, 404 | — |
| `GET /api/Notification/user/{userId}/unread` | JWT | — | — | `List<NotificationDto>` | 200, 404 | — |
| `GET /api/Notification/{id}` | JWT | — | — | `NotificationDto` | 200, 404 | — |
| `POST /api/Notification/{id}/mark-as-read` | JWT | — | `MarkAsReadCommand` | `Guid` | 200, 400 | notificationId |
| `POST /api/Notification/user/{userId}/mark-all-as-read` | JWT | — | `MarkAllAsReadCommand` | `int` | 200, 400 | — |
| `DELETE /api/Notification/{id}` | JWT | — | `DeleteNotificationCommand` | `Guid` | 200, 400 | notificationId |
| `POST /api/Notification/user/{userId}/device-token` | JWT | — | `RegisterDeviceTokenCommand` | `Guid` | 200, 400, 403 | userId |
| `DELETE /api/Notification/user/{userId}/device-token` | JWT | — | `UnregisterDeviceTokenCommand` | `bool` | 200, 403 | userId |

## Package

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Package/create` | JWT | — | `CreateServicePackageCommand` | `Guid` | 200, 400 | — |
| `POST /api/Package/purchase` | JWT | — | `PurchasePackageCommand` | `Guid` | 200, 400 | — |
| `POST /api/Package/reserve` | JWT | — | `ReservePackageSessionCommand` | `Guid` | 200, 400 | — |
| `POST /api/Package/consume` | JWT | — | `ConsumePackageSessionCommand` | `Guid` | 200, 400 | — |
| `POST /api/Package/release` | JWT | — | `ReleasePackageSessionCommand` | `Guid` | 200, 400 | — |
| `GET /api/Package/{customerPackageId}/balance` | JWT | — | — | `CustomerPackageBalanceDto` | 200, 404 | — |

## Product

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Product` | JWT | — | `CreateProductCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Product/stock-movement` | JWT | — | `RecordStockMovementCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Product/service-material` | JWT | — | `DefineServiceMaterialCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Product/consume` | JWT | — | `ConsumeServiceMaterialsCommand` | `int` | 200, 400 | ownerId |
| `GET /api/Product/low-stock/{businessId}` | JWT | — | — | `List<LowStockProductDto>` | 200, 404 | — |

## PublicPage

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/PublicPage/publish` | JWT | — | `PublishPublicPageCommand` | `Guid` | 200, 400 | — |
| `GET /api/PublicPage/by-slug/{slug}` | Açık | — | — | `PublicPageDto` | 200, 404 | — |
| `POST /api/PublicPage/tracking/event` | Açık | — | `RecordTrackingEventCommand` | `bool` | 200, 400 | — |
| `GET /api/PublicPage/stats/{businessId}` | JWT | — | — | `List<TrackingLinkStatsDto>` | 200, 404 | — |

## Reengagement

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Reengagement/rule` | JWT | — | `CreateReengagementRuleCommand` | `Guid` | 200, 400 | — |
| `GET /api/Reengagement/candidates/{businessId}` | JWT | — | — | `List<ReengagementCandidateDto>` | 200, 404 | — |
| `POST /api/Reengagement/mark-notified` | JWT | — | `MarkReengagementNotifiedCommand` | `Guid` | 200, 400 | — |

## Report

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/Report/dashboard` | JWT | `businessId Guid`, `date DateTime? = null` | — | `BusinessDashboardDto` | 200, 404 | — |

## Review

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/Review/business/{businessId}` | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<ReviewDto>` | 200, 404 | — |
| `GET /api/Review/user/{userId}` | JWT | `pageNumber int = 1`, `pageSize int = 10` | — | `List<ReviewDto>` | 200, 404 | — |
| `GET /api/Review/{id}` | JWT | — | — | `ReviewDto` | 200, 404 | — |
| `POST /api/Review` | JWT | — | `AddReviewCommand` | `Guid` | 200, 400 | userId |
| `PUT /api/Review` | JWT | — | `UpdateReviewCommand` | `Guid` | 200, 400 | userId |
| `DELETE /api/Review/{id}` | JWT | — | `DeleteReviewCommand` | `Guid` | 200, 400 | reviewId, userId |
| `POST /api/Review/{id}/hide` | Admin / SuperAdmin | — | `HideReviewCommand` | `Guid` | 200, 400 | reviewId |
| `POST /api/Review/{id}/show` | Admin / SuperAdmin | — | `ShowReviewCommand` | `Guid` | 200, 400 | reviewId |

## Sale

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Sale/create` | JWT | — | `CreateSaleCommand` | `Guid` | 200, 400 | — |
| `POST /api/Sale/refund` | JWT | — | `RefundPaymentCommand` | `Guid` | 200, 400 | — |
| `GET /api/Sale/daily-summary` | JWT | `businessId Guid`, `date DateTime` | — | `DailySalesSummaryDto` | 200, 404 | — |

## ServiceCategory

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/ServiceCategory/tree` | Açık | `lang string = "tr"`, `onlyActive bool = true` | — | `List<ServiceCategoryDto>` | 200 | — |
| `GET /api/ServiceCategory/flat` | Açık | `lang string = "tr"`, `onlyActive bool = true`, `onlyLeaves bool = false`, `parentCategoryId Guid? = null` | — | `List<ServiceCategoryDto>` | 200 | — |
| `GET /api/ServiceCategory/{id}` | Açık | `lang string = "tr"` | — | `ServiceCategoryDto` | 200, 404 | — |
| `GET /api/ServiceCategory/{id}/subcategories` | Açık | `lang string = "tr"`, `onlyActive bool = true` | — | `List<ServiceCategoryDto>` | 200, 404 | — |

## Service

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Service` | JWT | — | `CreateServiceCommand` | `Guid` | 200, 400 | ownerId |
| `PUT /api/Service` | JWT | — | `UpdateServiceCommand` | `Guid` | 200, 400 | ownerId |
| `POST /api/Service/{id}/activate` | JWT | — | `ActivateServiceCommand` | `Guid` | 200, 400 | activatedBy, ownerId, serviceId |
| `POST /api/Service/{id}/deactivate` | JWT | — | `DeactivateServiceCommand` | `Guid` | 200, 400 | deactivatedBy, ownerId, serviceId |
| `GET /api/Service/{id}` | JWT | — | — | `ServiceDto` | 200, 404 | — |
| `GET /api/Service/business/{businessId}` | JWT | `isActive bool? = null`, `pageNumber int = 1`, `pageSize int = 10` | — | `List<ServiceDto>` | 200, 404 | — |
| `GET /api/Service/{serviceId}/employees` | JWT | — | — | `List<EmployeeDto>` | 200, 403, 404 | — |
| `POST /api/Service/{serviceId}/employees` | JWT | — | `AssignServiceEmployeesRequest` | `List<Guid>` | 200, 400, 403, 404 | — |
| `DELETE /api/Service/{serviceId}/employees/{employeeId}` | JWT | — | — | `Guid` | 200, 400, 403, 404 | — |
| `GET /api/Service/search` | Açık | `businessId Guid? = null`, `serviceCategoryId Guid? = null`, `isActive bool? = null`, `searchTerm string? = null`, `pageNumber int = 1`, `pageSize int = 20` | — | `List<ServiceDto>` | 200, 400 | — |

## Subscription

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Subscription/plan` | Admin / SuperAdmin | — | `CreatePlanCommand` | `Guid` | 200, 400, 403 | — |
| `POST /api/Subscription/assign` | Admin / SuperAdmin | — | `AssignSubscriptionCommand` | `Guid` | 200, 400, 403 | — |
| `POST /api/Subscription/override` | Admin / SuperAdmin | — | `GrantFeatureOverrideCommand` | `Guid` | 200, 400, 403 | — |

## User

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/User/change-password` | JWT | — | `ChangePasswordCommand` | `Guid` | 200, 400 | userId |
| `PUT /api/User/profile` | JWT | — | `UpdateUserProfileCommand` | `Guid` | 200, 400 | userId |
| `PUT /api/User/language` | JWT | — | `UpdateUserLanguageCommand` | `Guid` | 200, 400, 404 | userId |
| `GET /api/User/{id}` | JWT | — | — | `UserDto` | 200, 404 | — |
| `GET /api/User/email/{email}` | Admin / SuperAdmin | — | — | `UserDto` | 200, 404 | — |
| `POST /api/User/verify-email` | JWT | — | `VerifyEmailCommand` | `Guid` | 200, 400 | userId |
| `POST /api/User/delete-account` | JWT | — | `DeleteAccountCommand` | `bool` | 200, 400, 401, 404 | — |

## Waitlist

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `POST /api/Waitlist/join` | JWT | — | `JoinWaitlistCommand` | `Guid` | 200, 400 | — |
| `POST /api/Waitlist/offers` | JWT | — | `CreateWaitlistOffersCommand` | `List<Guid>` | 200, 400 | — |
| `POST /api/Waitlist/accept` | JWT | — | `AcceptWaitlistOfferCommand` | `Guid` | 200, 400 | — |
| `POST /api/Waitlist/cancel` | JWT | — | `CancelWaitlistEntryCommand` | `Guid` | 200, 400 | — |

## WorkingHour

| İstek | Erişim | Sorgu / başlık | JSON gövdesi | Başarı değeri | Bildirilen HTTP kodları | Sunucunun atadığı gövde alanları |
|---|---|---|---|---|---|---|
| `GET /api/WorkingHour/business/{businessId}` | JWT | — | — | `List<WorkingHourDto>` | 200, 404 | — |
| `GET /api/WorkingHour/business/{businessId}/day/{day}` | JWT | — | — | `WorkingHourDto` | 200, 404 | — |
| `POST /api/WorkingHour` | JWT | — | `AddWorkingHourCommand` | `Guid` | 200, 400 | ownerId |
| `PUT /api/WorkingHour` | JWT | — | `UpdateWorkingHourCommand` | `Guid` | 200, 400 | ownerId |
| `DELETE /api/WorkingHour/{id}` | JWT | — | `RemoveWorkingHourCommand` | `Guid` | 200, 400 | ownerId, workingHourId |
| `POST /api/WorkingHour/{id}/close` | JWT | — | `SetClosedCommand` | `Guid` | 200, 400 | ownerId, workingHourId |
| `POST /api/WorkingHour/{id}/open` | JWT | — | `SetOpenCommand` | `Guid` | 200, 400 | ownerId, workingHourId |

## Veri sözlüğü

Alan adları JSON yazımıyla verilmiştir. `?` null kabul eden C# tipini, `List<T>` JSON dizisini, `Guid` UUID metnini, `TimeSpan` saat/süre metnini gösterir. Enum tipleri JSON gövdesinde sayıdır. Null kabulü ve alanın işlem için zorunlu olması ayrı kurallardır. Denetim için satırdaki bağlantı modelin kaynak dosyasını açar.

| Tip | Alanlar veya enum değerleri |
|---|---|
| [AcceptWaitlistOfferCommand](../Rezervise.Application/Features/Waitlist/Commands/AcceptWaitlistOffer/AcceptWaitlistOfferCommand.cs) | `offerId Guid` |
| [AccrueCommissionCommand](../Rezervise.Application/Features/Commissions/Commands/AccrueCommission/AccrueCommissionCommand.cs) | `businessId Guid`, `ownerId Guid`, `employeeId Guid`, `saleLineId Guid?`, `serviceId Guid?`, `productId Guid?`, `baseAmount decimal` |
| [ActivateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/ActivateBusiness/ActivateBusinessCommand.cs) | `businessId Guid`, `ownerId Guid`, `activatedBy string?` |
| [ActivateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/ActivateEmployee/ActivateEmployeeCommand.cs) | `employeeId Guid`, `businessId Guid`, `ownerId Guid` |
| [ActivateServiceCommand](../Rezervise.Application/Features/Services/Commands/ActivateService/ActivateServiceCommand.cs) | `serviceId Guid`, `businessId Guid`, `ownerId Guid`, `activatedBy string?` |
| [AddCashMovementCommand](../Rezervise.Application/Features/Cash/Commands/AddCashMovement/AddCashMovementCommand.cs) | `cashSessionId Guid`, `movementType EnumCashMovementType`, `amount decimal`, `reason string?` |
| [AddFavoriteCommand](../Rezervise.Application/Features/Favorites/Commands/AddFavorite/AddFavoriteCommand.cs) | `userId Guid`, `businessId Guid`, `note string?` |
| [AddReviewCommand](../Rezervise.Application/Features/Reviews/Commands/AddReview/AddReviewCommand.cs) | `userId Guid`, `businessId Guid`, `appointmentId Guid?`, `rating int`, `comment string` |
| [AddToBlacklistCommand](../Rezervise.Application/Features/Blacklists/Commands/AddToBlacklist/AddToBlacklistCommand.cs) | `requesterId Guid`, `userId Guid`, `businessId Guid`, `reason string?` |
| [AddWorkingHourCommand](../Rezervise.Application/Features/WorkingHours/Commands/AddWorkingHour/AddWorkingHourCommand.cs) | `businessId Guid`, `ownerId Guid`, `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool` |
| [Address](../Rezervise.Domain/ValueObjects/Address.cs) | `cityId int`, `districtId int?`, `localityId int?`, `neighborhoodId int?`, `street string`, `buildingNumber string?`, `apartmentNumber string?`, `postalCode string?`, `coordinates Coordinates?` |
| [AddressDto](../Rezervise.Application/Common/DTOs/AddressDto.cs) | `cityId int`, `city string?`, `districtId int?`, `district string?`, `localityId int?`, `neighborhoodId int?`, `country string?`, `street string?`, `postalCode string?`, `buildingNumber string?`, `apartmentNumber string?`, `coordinates CoordinatesDto?`, `fullAddress string?` |
| [AppointmentDto](../Rezervise.Application/Common/DTOs/AppointmentDto.cs) | `id Guid`, `userId Guid`, `businessId Guid`, `serviceId Guid`, `employeeId Guid`, `appointmentDate DateTime`, `endTime DateTime?`, `status string`, `notes string?`, `cancellationReason string?`, `cancelledAt DateTime?`, `completedAt DateTime?`, `isReminderSent bool`, `reminderSentAt DateTime?`, `createdAt DateTime`, `userFullName string?`, `userEmail string?`, `businessName string?`, `serviceName string?`, `employeeFullName string?`, `employeeTitle string?` |
| [AppointmentHistoryDto](../Rezervise.Application/Common/DTOs/AppointmentHistoryDto.cs) | `id Guid`, `appointmentId Guid`, `oldStatus EnumAppointmentStatus`, `newStatus EnumAppointmentStatus`, `changeReason string?`, `changedAt DateTime`, `changedBy string?`, `ipAddress string?`, `userAgent string?`, `additionalData Dictionary<string, object>?`, `oldStatusName string`, `newStatusName string` |
| [ApproveTimeOffCommand](../Rezervise.Application/Features/Employees/Commands/ApproveTimeOff/ApproveTimeOffCommand.cs) | `timeOffId Guid`, `requesterId Guid` |
| [AssignSubscriptionCommand](../Rezervise.Application/Features/Subscriptions/Commands/AssignSubscription/AssignSubscriptionCommand.cs) | `businessId Guid`, `planId Guid`, `startAt DateTime`, `endAt DateTime?` |
| [AssignServiceEmployeesRequest](../Rezervise.Api.Mobil/Controllers/ServiceController.cs) | `employeeIds List<Guid>` |
| [AttributeAppointmentCommand](../Rezervise.Application/Features/Marketing/Commands/AttributeAppointment/AttributeAppointmentCommand.cs) | `appointmentId Guid`, `businessId Guid`, `campaignId Guid?`, `trackingLinkId Guid?`, `firstTouchSource string?`, `lastTouchSource string?`, `attributionModel EnumAttributionModel` |
| [AutocompleteItemDto](../Rezervise.Application/Common/DTOs/AutocompleteItemDto.cs) | `id string`, `name string`, `type string`, `parentId string?`, `parentName string?` |
| [AvailableSlotDto](../Rezervise.Application/Common/DTOs/AvailableSlotDto.cs) | `startTime DateTime`, `endTime DateTime`, `isAvailable bool` |
| [BlacklistEntryDto](../Rezervise.Application/Common/DTOs/BlacklistEntryDto.cs) | `id Guid`, `userId Guid`, `userFullName string`, `userEmail string`, `userPhoneNumber string?`, `businessId Guid`, `businessName string`, `reason string?`, `appointmentCount int`, `blacklistedAt DateTime`, `removedAt DateTime?`, `removedBy string?`, `removeReason string?`, `isActive bool` |
| [BusinessCategoryDto](../Rezervise.Application/Common/DTOs/BusinessCategoryDto.cs) | `id Guid`, `name string`, `description string?`, `iconUrl string?`, `imageUrl string?`, `displayOrder int`, `isActive bool`, `correspondingBusinessType EnumBusinessType?`, `parentCategoryId Guid?`, `parentCategoryName string?`, `subCategoryCount int`, `businessCount int`, `subCategories List<BusinessCategoryDto>` |
| [BusinessDashboardDto](../Rezervise.Application/Features/Reporting/Queries/GetBusinessDashboard/BusinessDashboardDto.cs) | `businessId Guid`, `date DateTime`, `bugunkiRandevular int`, `tamamlanan int`, `iptaller int`, `noShow int`, `dolulukOrani decimal` |
| [BusinessDetailDto](../Rezervise.Application/Common/DTOs/BusinessDetailDto.cs) | `id Guid`, `name string`, `description string?`, `businessType EnumBusinessType`, `address AddressDto?`, `phoneNumber ContactValueDto?`, `email ContactValueDto?`, `websiteUrl string?`, `logoUrl string?`, `isActive bool`, `isVerified bool`, `isApproved bool`, `isClosureRequested bool`, `closureRequestedAt DateTime?`, `closureRequestReason string?`, `closedAt DateTime?`, `rating decimal?`, `totalReviews int`, `ownerId Guid`, `createdAt DateTime` |
| [BusinessDto](../Rezervise.Application/Common/DTOs/BusinessDto.cs) | `id Guid`, `name string`, `description string?`, `businessType EnumBusinessType`, `address string`, `phoneNumber string`, `email string`, `websiteUrl string?`, `logoUrl string?`, `isActive bool`, `isVerified bool`, `isApproved bool`, `isClosureRequested bool`, `closureRequestedAt DateTime?`, `closureRequestReason string?`, `closedAt DateTime?`, `rating decimal?`, `totalReviews int`, `ownerId Guid`, `createdAt DateTime` |
| [BusinessSpecialClosureDto](../Rezervise.Application/Common/DTOs/BusinessSpecialClosureDto.cs) | `id Guid`, `businessId Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `startTime TimeSpan?`, `endTime TimeSpan?`, `reason string?` |
| [BusinessSpecialWorkingHourDto](../Rezervise.Application/Features/Employees/Queries/GetBusinessSpecialWorkingHours/GetBusinessSpecialWorkingHoursQuery.cs) | `id Guid`, `employeeId Guid`, `employeeName string`, `date DateTime`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool`, `status EnumApprovalStatus`, `approvedBy string?` |
| [CampaignRoiDto](../Rezervise.Application/Common/DTOs/CampaignRoiDto.cs) | `campaignId Guid`, `campaignName string`, `totalSpend decimal`, `attributedAppointments int`, `attributedCompleted int`, `roasDesc string` |
| [CancelAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/CancelAppointment/CancelAppointmentCommand.cs) | `appointmentId Guid`, `userId Guid`, `reason string?`, `cancelledBy string?` |
| [CancelClosureRequestCommand](../Rezervise.Application/Features/Businesses/Commands/CancelClosureRequest/CancelClosureRequestCommand.cs) | `businessId Guid`, `ownerId Guid`, `cancelledBy string?` |
| [CancelWaitlistEntryCommand](../Rezervise.Application/Features/Waitlist/Commands/CancelWaitlistEntry/CancelWaitlistEntryCommand.cs) | `entryId Guid` |
| [CashSessionCloseResult](../Rezervise.Application/Features/Cash/Commands/CloseCashSession/CloseCashSessionCommand.cs) | `cashSessionId Guid`, `expectedCash decimal`, `countedCash decimal`, `difference decimal` |
| [ChangePasswordCommand](../Rezervise.Application/Features/Users/Commands/ChangePassword/ChangePasswordCommand.cs) | `userId Guid`, `currentPassword string`, `newPassword string` |
| [CityDto](../Rezervise.Application/Common/DTOs/CityDto.cs) | `id int`, `name string`, `countryCode string`, `isActive bool` |
| [CloseCashSessionCommand](../Rezervise.Application/Features/Cash/Commands/CloseCashSession/CloseCashSessionCommand.cs) | `cashSessionId Guid`, `countedCash decimal` |
| [CompleteAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/CompleteAppointment/CompleteAppointmentCommand.cs) | `appointmentId Guid`, `businessId Guid`, `completedBy string?` |
| [ConfirmAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/ConfirmAppointment/ConfirmAppointmentCommand.cs) | `appointmentId Guid`, `businessId Guid`, `confirmedBy string?` |
| [ConsumeMaterialLine](../Rezervise.Application/Features/Inventory/Commands/ConsumeServiceMaterials/ConsumeServiceMaterialsCommand.cs) | `productId Guid`, `quantity decimal` |
| [ConsumePackageSessionCommand](../Rezervise.Application/Features/Packages/Commands/ConsumePackageSession/ConsumePackageSessionCommand.cs) | `customerPackageId Guid`, `serviceId Guid`, `appointmentId Guid` |
| [ConsumeServiceMaterialsCommand](../Rezervise.Application/Features/Inventory/Commands/ConsumeServiceMaterials/ConsumeServiceMaterialsCommand.cs) | `businessId Guid`, `ownerId Guid`, `appointmentId Guid`, `materials List<ConsumeMaterialLine>` |
| [ContactValueDto](../Rezervise.Application/Common/DTOs/ContactValueDto.cs) | `value string?` |
| [Coordinates](../Rezervise.Domain/ValueObjects/Coordinates.cs) | `latitude double?`, `longitude double?` |
| [CoordinatesDto](../Rezervise.Application/Common/DTOs/AddressDto.cs) | `latitude double?`, `longitude double?` |
| [CreateAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/CreateAppointment/CreateAppointmentCommand.cs) | `userId Guid`, `businessId Guid`, `serviceId Guid`, `employeeId Guid`, `appointmentDate DateTime`, `notes string?` |
| [CreateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/CreateBusiness/CreateBusinessCommand.cs) | `name string`, `description string?`, `businessType EnumBusinessType`, `address Address`, `phoneNumber PhoneNumber`, `email Email`, `websiteUrl string?`, `logoUrl string?`, `ownerId Guid`, `categoryId Guid?`, `workingHours List<WorkingHourInput>?`, `ownerWorksWithBusinessHours bool?` |
| [CreateBusinessSpecialClosureCommand](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/CreateBusinessSpecialClosure/CreateBusinessSpecialClosureCommand.cs) | `businessId Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `startTime TimeSpan?`, `endTime TimeSpan?`, `reason string?` |
| [CreateCampaignCommand](../Rezervise.Application/Features/Marketing/Commands/CreateCampaign/CreateCampaignCommand.cs) | `businessId Guid`, `name string`, `channel EnumCampaignChannel`, `externalCampaignId string?`, `startAt DateTime?`, `endAt DateTime?` |
| [CreateCashRegisterCommand](../Rezervise.Application/Features/Cash/Commands/CreateCashRegister/CreateCashRegisterCommand.cs) | `businessId Guid`, `name string` |
| [CreateCategoryCommand](../Rezervise.Application/Features/BusinessCategories/Commands/CreateCategory/CreateCategoryCommand.cs) | `name string`, `description string?`, `iconUrl string?`, `imageUrl string?`, `displayOrder int`, `correspondingBusinessType EnumBusinessType?`, `parentCategoryId Guid?` |
| [CreateCommissionRuleCommand](../Rezervise.Application/Features/Commissions/Commands/CreateCommissionRule/CreateCommissionRuleCommand.cs) | `businessId Guid`, `ownerId Guid`, `employeeId Guid?`, `serviceId Guid?`, `productId Guid?`, `calculationType EnumCommissionCalculationType`, `rate decimal`, `fixedAmount decimal`, `effectiveFrom DateTime`, `effectiveTo DateTime?` |
| [CreateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/CreateEmployee/CreateEmployeeCommand.cs) | `firstName string`, `lastName string`, `title string?`, `bio string?`, `profilePictureUrl string?`, `phoneNumber string`, `email string?`, `businessId Guid`, `ownerId Guid`, `displayOrder int`, `createAccount bool`, `accountEmail string?`, `password string?`, `workingHours List<EmployeeWorkingHourInput>?` |
| [CreateImportJobCommand](../Rezervise.Application/Features/Imports/Commands/CreateImportJob/CreateImportJobCommand.cs) | `businessId Guid`, `sourceSystem string`, `fileName string`, `csvContent string` |
| [CreatePlanCommand](../Rezervise.Application/Features/Subscriptions/Commands/CreatePlan/CreatePlanCommand.cs) | `name string`, `price decimal`, `currency string`, `billingPeriod Domain.Enums.EnumBillingPeriod`, `features List<CreatePlanFeatureDto>` |
| [CreatePlanFeatureDto](../Rezervise.Application/Features/Subscriptions/Commands/CreatePlan/CreatePlanCommand.cs) | `featureId Guid`, `isEnabled bool`, `includedQuota int?` |
| [CreateProductCommand](../Rezervise.Application/Features/Inventory/Commands/CreateProduct/CreateProductCommand.cs) | `businessId Guid`, `ownerId Guid`, `sku string`, `barcode string?`, `name string`, `categoryId Guid?`, `unit string`, `purchasePrice decimal`, `salePrice decimal`, `minimumStock decimal` |
| [CreateReengagementRuleCommand](../Rezervise.Application/Features/Reengagement/Commands/CreateReengagementRule/CreateReengagementRuleCommand.cs) | `businessId Guid`, `serviceId Guid?`, `templateMessage string`, `intervalDays int`, `leadDays int`, `maxMessagesPerCycle int`, `cooldownDays int`, `isEnabled bool` |
| [CreateSaleCommand](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommand.cs) | `businessId Guid`, `appointmentId Guid?`, `customerId Guid?`, `currency string?`, `discountTotal decimal`, `lines List<SaleLineInput>`, `payments List<PaymentInput>` |
| [CreateServiceCommand](../Rezervise.Application/Features/Services/Commands/CreateService/CreateServiceCommand.cs) | `name string`, `description string?`, `price decimal?`, `currency string`, `durationInMinutes int`, `serviceCategoryId Guid`, `businessId Guid`, `ownerId Guid` |
| [CreateServicePackageCommand](../Rezervise.Application/Features/Packages/Commands/CreateServicePackage/CreateServicePackageCommand.cs) | `businessId Guid`, `name string`, `price decimal`, `validityDays int`, `items List<ServicePackageItemInput>` |
| [CreateWaitlistOffersCommand](../Rezervise.Application/Features/Waitlist/Commands/CreateWaitlistOffers/CreateWaitlistOffersCommand.cs) | `businessId Guid`, `slotStart DateTime`, `serviceId Guid`, `maxOffers int` |
| [CustomerPackageBalanceDto](../Rezervise.Application/Features/Packages/Queries/GetCustomerPackageBalance/GetCustomerPackageBalanceQuery.cs) | `customerPackageId Guid`, `servicePackageId Guid`, `businessId Guid`, `customerId Guid`, `status EnumCustomerPackageStatus`, `expiresAt DateTime`, `purchasedTotal int`, `activeReservations int`, `consumed int`, `remaining int` |
| [DailySalesSummaryDto](../Rezervise.Application/Features/Sales/Queries/GetDailySalesSummary/GetDailySalesSummaryQuery.cs) | `date DateTime`, `businessId Guid`, `salesCount int`, `totalSales decimal`, `cashCollected decimal`, `cardCollected decimal`, `totalExpenses decimal`, `outstandingReceivables decimal`, `isCashOpen bool` |
| [DeactivateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/DeactivateBusiness/DeactivateBusinessCommand.cs) | `businessId Guid`, `ownerId Guid`, `deactivatedBy string?`, `reason string?` |
| [DeactivateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/DeactivateEmployee/DeactivateEmployeeCommand.cs) | `employeeId Guid`, `businessId Guid`, `ownerId Guid`, `reason string?` |
| [DeactivateServiceCommand](../Rezervise.Application/Features/Services/Commands/DeactivateService/DeactivateServiceCommand.cs) | `serviceId Guid`, `businessId Guid`, `ownerId Guid`, `deactivatedBy string?`, `reason string?` |
| [DefineServiceMaterialCommand](../Rezervise.Application/Features/Inventory/Commands/DefineServiceMaterial/DefineServiceMaterialCommand.cs) | `businessId Guid`, `ownerId Guid`, `serviceId Guid`, `productId Guid`, `quantityPerService decimal`, `unit string` |
| [DeleteAccountCommand](../Rezervise.Application/Features/Users/Commands/DeleteAccount/DeleteAccountCommand.cs) | `currentPassword string`, `reason string?` |
| [DeleteCategoryCommand](../Rezervise.Application/Features/BusinessCategories/Commands/DeleteCategory/DeleteCategoryCommand.cs) | `categoryId Guid` |
| [DeleteNotificationCommand](../Rezervise.Application/Features/Notifications/Commands/DeleteNotification/DeleteNotificationCommand.cs) | `notificationId Guid` |
| [DeleteReviewCommand](../Rezervise.Application/Features/Reviews/Commands/DeleteReview/DeleteReviewCommand.cs) | `reviewId Guid`, `userId Guid` |
| [DistrictDto](../Rezervise.Application/Common/DTOs/DistrictDto.cs) | `id int`, `name string`, `cityId int`, `isActive bool` |
| [Email](../Rezervise.Domain/ValueObjects/Email.cs) | `value string` |
| [EmployeeAccountDto](../Rezervise.Application/Common/DTOs/EmployeeAccountDto.cs) | `employeeId Guid`, `isLinked bool`, `userId Guid?`, `email string?`, `phoneNumber string?`, `role EnumUserRole?`, `accountStatus EnumAccountStatus?`, `createdAt DateTime?` |
| [EmployeeDto](../Rezervise.Application/Common/DTOs/EmployeeDto.cs) | `id Guid`, `firstName string`, `lastName string`, `title string?`, `bio string?`, `profilePictureUrl string?`, `phoneNumber string`, `email string?`, `businessId Guid`, `businessName string?`, `isActive bool`, `isAvailableForBooking bool`, `displayOrder int`, `canListEmployees bool`, `canManageOwnWorkingHours bool`, `canManageOwnTimeOffs bool`, `canManageOwnSpecialWorkingHours bool`, `specialWorkingHourApprovalRequired bool`, `createdAt DateTime`, `fullName string`, `displayName string` |
| [EmployeeLeaveRequest](../Rezervise.Api.Mobil/Controllers/EmployeeLeavesController.cs) | `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `type EnumTimeOffType`, `reason string?` |
| [EmployeePermissionsDto](../Rezervise.Application/Features/Employees/Queries/GetEmployeePermissions/GetEmployeePermissionsQuery.cs) | `employeeId Guid`, `isManager bool`, `canListEmployees bool`, `canCreateEmployee bool`, `canCreateEmployeeAccount bool`, `canEditAllWorkingHours bool`, `canEditOwnWorkingHours bool`, `canAddLeaveForOthers bool`, `canRequestOwnLeave bool`, `canEditOthersLeaves bool`, `canEditOwnLeaves bool`, `canEditOthersSpecialHours bool`, `canEditOwnSpecialHours bool`, `requireApprovalForOwnLeave bool`, `requireApprovalForOwnSpecialHours bool` |
| [EmployeePermissionsRequest](../Rezervise.Api.Mobil/Controllers/BusinessEmployeesController.cs) | `canListEmployees bool?`, `canManageOwnWorkingHours bool?`, `canManageOwnTimeOffs bool?`, `canManageOwnSpecialWorkingHours bool?`, `specialWorkingHourApprovalRequired bool?`, `canCreateEmployee bool?`, `canCreateEmployeeAccount bool?`, `canEditAllWorkingHours bool?`, `canAddLeaveForOthers bool?`, `canEditOthersLeaves bool?`, `canEditOthersSpecialHours bool?`, `canEditOwnLeaves bool?`, `requireApprovalForOwnLeave bool?`, `reason string?` |
| [EmployeeSpecialWorkingHourDto](../Rezervise.Application/Common/DTOs/EmployeeSpecialWorkingHourDto.cs) | `id Guid`, `employeeId Guid`, `date DateTime`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool`, `status EnumApprovalStatus`, `approvedBy string?` |
| [EmployeeSpecialWorkingHourInput](../Rezervise.Application/Common/DTOs/EmployeeSpecialWorkingHourDto.cs) | `date DateTime`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool` |
| [EmployeeTimeOffDto](../Rezervise.Application/Common/DTOs/EmployeeTimeOffDto.cs) | `id Guid`, `employeeId Guid`, `businessId Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `type EnumTimeOffType`, `reason string?`, `status EnumTimeOffStatus`, `createdByUserId Guid`, `approvedBy string?`, `createdAt DateTime`, `updatedAt DateTime?` |
| [EmployeeWorkingHourDto](../Rezervise.Application/Common/DTOs/EmployeeWorkingHourDto.cs) | `id Guid`, `employeeId Guid`, `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?`, `isClosed bool`, `dayName string` |
| [EmployeeWorkingHourInput](../Rezervise.Application/Common/DTOs/WorkingHourInput.cs) | `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool`, `breakStartTime TimeSpan?`, `breakEndTime TimeSpan?` |
| [EnumAccountStatus](../Rezervise.Domain/Enums/EnumAccountStatus.cs) | `Active = 0`, `Inactive = 1`, `Locked = 2`, `PendingVerification = 3`, `Deleted = 4` |
| [EnumAppointmentStatus](../Rezervise.Domain/Enums/EnumAppointmentStatus.cs) | `Pending = 0`, `Confirmed = 1`, `Completed = 2`, `Cancelled = 3`, `NoShow = 4`, `Rescheduled = 5` |
| [EnumApprovalStatus](../Rezervise.Domain/Enums/EnumApprovalStatus.cs) | `Pending = 0`, `Approved = 1`, `Rejected = 2` |
| [EnumAttributionModel](../Rezervise.Domain/Enums/EnumAttributionModel.cs) | `LastNonDirectClick = 0`, `FirstKnownTouch = 1`, `Direct = 2`, `Organic = 3`, `Paid = 4`, `Unknown = 5` |
| [EnumBillingPeriod](../Rezervise.Domain/Enums/EnumBillingPeriod.cs) | `Monthly = 0`, `Yearly = 1` |
| [EnumBusinessType](../Rezervise.Domain/Enums/EnumBusinessType.cs) | `Barber = 0`, `Dentist = 1`, `Tattoo = 2`, `Waxing = 3`, `Hairdresser = 4`, `NailSalon = 5`, `Spa = 6`, `Massage = 7`, `Makeup = 8`, `Piercing = 9`, `Physiotherapy = 10`, `HealthCenter = 11`, `Psychologist = 12`, `BeautyCenter = 13`, `CosmeticClinic = 14`, `PersonalTrainer = 15`, `YogaStudio = 16`, `Nutritionist = 17`, `Acupuncture = 18`, `Chiropractor = 19`, `Optometrist = 20`, `Dermatologist = 21`, `Other = 99` |
| [EnumCampaignChannel](../Rezervise.Domain/Enums/EnumCampaignChannel.cs) | `Instagram = 0`, `MetaAds = 1`, `GoogleAds = 2`, `Organic = 3`, `Direct = 4`, `Other = 5` |
| [EnumCashMovementType](../Rezervise.Domain/Enums/EnumCashMovementType.cs) | `CashIn = 0`, `CashOut = 1`, `CashDrop = 2`, `CashRecount = 3` |
| [EnumCommissionCalculationType](../Rezervise.Domain/Enums/EnumCommissionCalculationType.cs) | `ServicePercent = 0`, `EmployeePercent = 1`, `FixedPerService = 2`, `ProductPercent = 3`, `TieredPercent = 4` |
| [EnumConsentChannel](../Rezervise.Domain/Enums/EnumConsentChannel.cs) | `Sms = 0`, `Email = 1`, `WhatsApp = 2`, `Push = 3` |
| [EnumConsentPurpose](../Rezervise.Domain/Enums/EnumConsentPurpose.cs) | `Transactional = 0`, `Marketing = 1`, `Analytics = 2` |
| [EnumCustomerPackageStatus](../Rezervise.Domain/Enums/EnumCustomerPackageStatus.cs) | `Active = 0`, `Expired = 1`, `Exhausted = 2`, `Cancelled = 3` |
| [EnumDevicePlatform](../Rezervise.Domain/Enums/EnumDevicePlatform.cs) | `Android = 0`, `Ios = 1` |
| [EnumImportRowStatus](../Rezervise.Domain/Enums/EnumImportRowStatus.cs) | `Pending = 0`, `Imported = 1`, `SkippedDuplicate = 2`, `Failed = 3` |
| [EnumImportStatus](../Rezervise.Domain/Enums/EnumImportStatus.cs) | `Uploaded = 0`, `Mapping = 1`, `Approved = 2`, `Processing = 3`, `Completed = 4`, `Failed = 5` |
| [EnumNotificationType](../Rezervise.Domain/Enums/EnumNotificationType.cs) | `AppointmentReminder = 0`, `AppointmentConfirmation = 1`, `AppointmentCancellation = 2`, `AppointmentReschedule = 3`, `Promotional = 4`, `System = 5`, `ReviewRequest = 6`, `BusinessVerification = 7`, `AppointmentCompleted = 8`, `AppointmentNoShow = 9`, `PaymentReminder = 10`, `PaymentConfirmation = 11`, `PaymentCancellation = 12`, `NewReview = 13`, `FavoriteReminder = 14`, `BusinessFollow = 15`, `Security = 16`, `NewMessage = 17`, `CancellationWarning = 18`, `Subscription = 19`, `SpecialDay = 20`, `Emergency = 21`, `Report = 22` |
| [EnumPaymentMethod](../Rezervise.Domain/Enums/EnumPaymentMethod.cs) | `Cash = 0`, `BankCard = 1`, `Transfer = 2`, `Online = 3`, `GiftCard = 4`, `PackageCredit = 5` |
| [EnumSaleItemType](../Rezervise.Domain/Enums/EnumSaleItemType.cs) | `Service = 0`, `Product = 1` |
| [EnumStockMovementType](../Rezervise.Domain/Enums/EnumStockMovementType.cs) | `PurchaseIn = 0`, `SaleOut = 1`, `ServiceConsumption = 2`, `Waste = 3`, `CustomerReturn = 4`, `StockCountAdjustment = 5`, `SupplierReturn = 6` |
| [EnumTimeOffStatus](../Rezervise.Domain/Enums/EnumTimeOffStatus.cs) | `Pending = 0`, `Approved = 1`, `Cancelled = 2`, `Rejected = 3` |
| [EnumTimeOffType](../Rezervise.Domain/Enums/EnumTimeOffType.cs) | `Vacation = 0`, `SickLeave = 1`, `PersonalLeave = 2`, `PublicHoliday = 3`, `UnpaidLeave = 4`, `Other = 99` |
| [EnumTrackingEventType](../Rezervise.Domain/Enums/EnumTrackingEventType.cs) | `LinkOpened = 0`, `ServiceViewed = 1`, `AppointmentRequested = 2`, `AppointmentConfirmed = 3`, `AppointmentCompleted = 4`, `PaymentReceived = 5` |
| [EnumUserRole](../Rezervise.Domain/Enums/EnumUserRole.cs) | `Customer = 0`, `BusinessOwner = 1`, `Admin = 2`, `SuperAdmin = 3`, `Employee = 4`, `Moderator = 5`, `Support = 6`, `PlatformAdmin = 7`, `FinanceAdmin = 8`, `SupportAgent = 9`, `MarketingAdmin = 10`, `ContentManager = 11`, `Auditor = 12`, `ReadOnlyAnalyst = 13` |
| [ExecuteImportJobCommand](../Rezervise.Application/Features/Imports/Commands/ExecuteImportJob/ExecuteImportJobCommand.cs) | `importJobId Guid`, `columnMapping string` |
| [FavoriteDto](../Rezervise.Application/Common/DTOs/FavoriteDto.cs) | `id Guid`, `userId Guid`, `businessId Guid`, `businessName string?`, `businessAddress string?`, `note string?`, `addedAt DateTime` |
| [GrantFeatureOverrideCommand](../Rezervise.Application/Features/Subscriptions/Commands/GrantFeatureOverride/GrantFeatureOverrideCommand.cs) | `businessId Guid`, `featureId Guid`, `isEnabled bool`, `quotaOverride int?`, `validFrom DateTime`, `validUntil DateTime?`, `reason string?` |
| [HideReviewCommand](../Rezervise.Application/Features/Reviews/Commands/HideReview/HideReviewCommand.cs) | `reviewId Guid`, `hiddenBy string?`, `reason string?` |
| [ImportJobResultDto](../Rezervise.Application/Common/DTOs/ImportJobResultDto.cs) | `importJobId Guid`, `businessId Guid`, `sourceSystem string`, `fileName string`, `status EnumImportStatus`, `totalRows int`, `importedRows int`, `failedRows int`, `skippedRows int`, `startedAt DateTime?`, `completedAt DateTime?`, `rows List<ImportRowResultDto>` |
| [ImportRowResultDto](../Rezervise.Application/Common/DTOs/ImportJobResultDto.cs) | `rowNumber int`, `sourceRecordKey string?`, `status EnumImportRowStatus`, `errorDetails string?` |
| [JoinWaitlistCommand](../Rezervise.Application/Features/Waitlist/Commands/JoinWaitlist/JoinWaitlistCommand.cs) | `businessId Guid`, `customerId Guid`, `serviceId Guid`, `preferredEmployeeId Guid?`, `earliestDate DateTime`, `latestDate DateTime?`, `preferredTimeRange string?` |
| [LinkEmployeeAccountRequest](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs) | `email string?`, `password string?` |
| [LocalityDto](../Rezervise.Application/Common/DTOs/LocalityDto.cs) | `id int`, `name string`, `districtId int`, `isActive bool` |
| [LoginCommand](../Rezervise.Application/Features/Users/Commands/Login/LoginCommand.cs) | `email string`, `password string` |
| [LoginResponse](../Rezervise.Application/Features/Users/Commands/Login/LoginCommand.cs) | `accessToken string`, `refreshToken string`, `expiration DateTime`, `userId Guid`, `email string`, `firstName string`, `lastName string`, `role string`, `languageCode string`, `pendingBusinessApproval bool` |
| [LowStockProductDto](../Rezervise.Application/Features/Inventory/Queries/GetLowStockProducts/GetLowStockProductsQuery.cs) | `id Guid`, `businessId Guid`, `sku string`, `name string`, `unit string`, `balance decimal`, `minimumStock decimal`, `shortage decimal` |
| [MarkAllAsReadCommand](../Rezervise.Application/Features/Notifications/Commands/MarkAllAsRead/MarkAllAsReadCommand.cs) | Boş nesne `{}` |
| [MarkAppointmentNoShowCommand](../Rezervise.Application/Features/Appointments/Commands/MarkAppointmentNoShow/MarkAppointmentNoShowCommand.cs) | `appointmentId Guid`, `userId Guid`, `changedBy string?` |
| [MarkAsReadCommand](../Rezervise.Application/Features/Notifications/Commands/MarkAsRead/MarkAsReadCommand.cs) | `notificationId Guid` |
| [MarkReengagementNotifiedCommand](../Rezervise.Application/Features/Reengagement/Commands/MarkReengagementNotified/MarkReengagementNotifiedCommand.cs) | `businessId Guid`, `customerId Guid`, `serviceId Guid`, `ruleId Guid`, `notificationId Guid?` |
| [NeighborhoodDto](../Rezervise.Application/Common/DTOs/NeighborhoodDto.cs) | `id int`, `name string`, `localityId int?`, `isActive bool` |
| [NotificationDto](../Rezervise.Application/Common/DTOs/NotificationDto.cs) | `id Guid`, `userId Guid`, `title string`, `message string`, `type EnumNotificationType`, `isRead bool`, `readAt DateTime?`, `sentAt DateTime`, `actionUrl string?`, `metadata Dictionary<string, string>` |
| [OpenCashSessionCommand](../Rezervise.Application/Features/Cash/Commands/OpenCashSession/OpenCashSessionCommand.cs) | `cashRegisterId Guid`, `openingCash decimal` |
| [PaymentInput](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommand.cs) | `amount decimal`, `paymentMethod EnumPaymentMethod` |
| [PhoneNumber](../Rezervise.Domain/ValueObjects/PhoneNumber.cs) | `value string`, `countryCode string`, `nationalNumber string` |
| [PublicPageDto](../Rezervise.Application/Common/DTOs/PublicPageDto.cs) | `businessId Guid`, `businessName string`, `slug string`, `services List<PublicPageServiceDto>` |
| [PublicPageServiceDto](../Rezervise.Application/Common/DTOs/PublicPageDto.cs) | `id Guid`, `name string`, `price decimal?`, `durationMinutes int` |
| [PublishPublicPageCommand](../Rezervise.Application/Features/PublicPages/Commands/PublishPublicPage/PublishPublicPageCommand.cs) | `businessId Guid`, `slug string`, `themeSettings string?`, `isPublished bool` |
| [PurchasePackageCommand](../Rezervise.Application/Features/Packages/Commands/PurchasePackage/PurchasePackageCommand.cs) | `servicePackageId Guid`, `customerId Guid` |
| [RecordCampaignSpendCommand](../Rezervise.Application/Features/Marketing/Commands/RecordCampaignSpend/RecordCampaignSpendCommand.cs) | `campaignId Guid`, `spendDate DateTime`, `amount decimal`, `currency string`, `dataSource string` |
| [RecordStockMovementCommand](../Rezervise.Application/Features/Inventory/Commands/RecordStockMovement/RecordStockMovementCommand.cs) | `businessId Guid`, `ownerId Guid`, `productId Guid`, `movementType EnumStockMovementType`, `quantity decimal`, `unitCost decimal?`, `referenceType string?`, `referenceId Guid?`, `occurredAt DateTime?` |
| [RecordTrackingEventCommand](../Rezervise.Application/Features/Tracking/Commands/RecordTrackingEvent/RecordTrackingEventCommand.cs) | `trackingCode string?`, `slug string?`, `eventType EnumTrackingEventType`, `anonymousSessionId Guid?`, `appointmentId Guid?` |
| [ReengagementCandidateDto](../Rezervise.Application/Features/Reengagement/Queries/GetReengagementCandidates/ReengagementCandidateDto.cs) | `customerId Guid`, `serviceId Guid`, `ruleId Guid`, `lastCompletedAt DateTime`, `visitCount int`, `medianIntervalDays int?`, `suggestedMessage string`, `isConsentKnown bool` |
| [RefreshTokenCommand](../Rezervise.Application/Features/Users/Commands/RefreshToken/RefreshTokenCommand.cs) | `accessToken string`, `refreshToken string` |
| [RefreshTokenResponse](../Rezervise.Application/Features/Users/Commands/RefreshToken/RefreshTokenCommand.cs) | `accessToken string`, `refreshToken string`, `expiration DateTime` |
| [RefundPaymentCommand](../Rezervise.Application/Features/Sales/Commands/RefundPayment/RefundPaymentCommand.cs) | `paymentId Guid`, `amount decimal`, `reason string?` |
| [RegisterDeviceTokenCommand](../Rezervise.Application/Features/DeviceTokens/Commands/RegisterDeviceToken/RegisterDeviceTokenCommandHandler.cs) | `token string`, `platform EnumDevicePlatform`, `userId Guid` |
| [RegisterUserCommand](../Rezervise.Application/Features/Users/Commands/RegisterUser/RegisterUserCommand.cs) | `firstName string`, `lastName string`, `email string?`, `phoneNumber string`, `password string`, `role EnumUserRole`, `dateOfBirth DateTime?`, `cityId int?`, `districtId int?`, `languageCode string?` |
| [RejectTimeOffCommand](../Rezervise.Application/Features/Employees/Commands/RejectTimeOff/RejectTimeOffCommand.cs) | `timeOffId Guid`, `requesterId Guid` |
| [ReleasePackageSessionCommand](../Rezervise.Application/Features/Packages/Commands/ReleasePackageSession/ReleasePackageSessionCommand.cs) | `appointmentId Guid` |
| [RemoveFavoriteCommand](../Rezervise.Application/Features/Favorites/Commands/RemoveFavorite/RemoveFavoriteCommand.cs) | `userId Guid`, `businessId Guid` |
| [RemoveFromBlacklistCommand](../Rezervise.Application/Features/Blacklists/Commands/RemoveFromBlacklist/RemoveFromBlacklistCommand.cs) | `blacklistEntryId Guid`, `businessId Guid`, `requesterId Guid`, `reason string?` |
| [RemoveWorkingHourCommand](../Rezervise.Application/Features/WorkingHours/Commands/RemoveWorkingHour/RemoveWorkingHourCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid` |
| [RescheduleAppointmentCommand](../Rezervise.Application/Features/Appointments/Commands/RescheduleAppointment/RescheduleAppointmentCommand.cs) | `appointmentId Guid`, `userId Guid`, `newEmployeeId Guid?`, `newAppointmentDate DateTime`, `rescheduledBy string?` |
| [ResendPhoneOtpCommand](../Rezervise.Application/Features/Users/Commands/ResendPhoneOtp/ResendPhoneOtpCommand.cs) | `phoneNumber string` |
| [ResendVerificationEmailCommand](../Rezervise.Application/Features/Users/Commands/ResendVerificationEmail/ResendVerificationEmailCommand.cs) | `email string` |
| [ReservePackageSessionCommand](../Rezervise.Application/Features/Packages/Commands/ReservePackageSession/ReservePackageSessionCommand.cs) | `customerPackageId Guid`, `serviceId Guid`, `appointmentId Guid` |
| [ReverseCommissionAccrualCommand](../Rezervise.Application/Features/Commissions/Commands/ReverseCommissionAccrual/ReverseCommissionAccrualCommand.cs) | `businessId Guid`, `ownerId Guid`, `accrualId Guid` |
| [ReviewDto](../Rezervise.Application/Common/DTOs/ReviewDto.cs) | `id Guid`, `userId Guid`, `businessId Guid`, `appointmentId Guid?`, `rating int`, `comment string`, `reviewDate DateTime`, `isVisible bool`, `userFullName string?`, `userEmail string?`, `businessName string?` |
| [SaleLineInput](../Rezervise.Application/Features/Sales/Commands/CreateSale/CreateSaleCommand.cs) | `itemType EnumSaleItemType`, `serviceId Guid?`, `productId Guid?`, `quantity decimal`, `unitPrice decimal`, `discountAmount decimal`, `taxAmount decimal`, `employeeId Guid` |
| [ServiceCategoryDto](../Rezervise.Application/Common/DTOs/ServiceCategoryDto.cs) | `id Guid`, `name string`, `description string?`, `iconUrl string?`, `colorHex string?`, `displayOrder int`, `isActive bool`, `isLeaf bool`, `parentCategoryId Guid?`, `parentCategoryName string?`, `subCategoryCount int`, `serviceCount int`, `depth int`, `subCategories List<ServiceCategoryDto>` |
| [ServiceDto](../Rezervise.Application/Common/DTOs/ServiceDto.cs) | `id Guid`, `name string`, `description string?`, `durationInMinutes int`, `serviceCategoryId Guid`, `serviceCategoryName string?`, `isActive bool`, `businessId Guid`, `businessName string?`, `businessAddress string?`, `createdAt DateTime` |
| [ServicePackageItemInput](../Rezervise.Application/Features/Packages/Commands/CreateServicePackage/CreateServicePackageCommand.cs) | `serviceId Guid`, `includedSessions int` |
| [SetClosedCommand](../Rezervise.Application/Features/WorkingHours/Commands/SetClosed/SetClosedCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid` |
| [SetCommunicationConsentCommand](../Rezervise.Application/Features/Consents/Commands/SetCommunicationConsent/SetCommunicationConsentCommand.cs) | `businessId Guid`, `customerId Guid`, `channel EnumConsentChannel`, `purpose EnumConsentPurpose`, `isAllowed bool`, `source string`, `evidenceReference string?` |
| [SetOpenCommand](../Rezervise.Application/Features/WorkingHours/Commands/SetOpen/SetOpenCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid` |
| [ShowReviewCommand](../Rezervise.Application/Features/Reviews/Commands/ShowReview/ShowReviewCommand.cs) | `reviewId Guid` |
| [SpecialWorkingHourDecisionRequest](../Rezervise.Api.Mobil/Controllers/BusinessSpecialWorkingHoursController.cs) | `reason string?` |
| [TrackingEventCountDto](../Rezervise.Application/Common/DTOs/TrackingLinkStatsDto.cs) | `eventType EnumTrackingEventType`, `count int` |
| [TrackingLinkStatsDto](../Rezervise.Application/Common/DTOs/TrackingLinkStatsDto.cs) | `linkId Guid`, `trackingCode string`, `source string`, `destinationPath string`, `totalOpens int`, `uniqueSessions int`, `eventCounts List<TrackingEventCountDto>` |
| [UnregisterDeviceTokenCommand](../Rezervise.Application/Features/DeviceTokens/Commands/UnregisterDeviceToken/UnregisterDeviceTokenCommandHandler.cs) | `token string`, `userId Guid` |
| [UpdateBusinessCommand](../Rezervise.Application/Features/Businesses/Commands/UpdateBusiness/UpdateBusinessCommand.cs) | `businessId Guid`, `ownerId Guid`, `name string`, `description string?`, `businessType EnumBusinessType`, `address Address`, `phoneNumber PhoneNumber`, `email Email`, `websiteUrl string?`, `logoUrl string?`, `categoryId Guid?` |
| [UpdateBusinessSpecialClosureCommand](../Rezervise.Application/Features/BusinessSpecialClosures/Commands/UpdateBusinessSpecialClosure/UpdateBusinessSpecialClosureCommand.cs) | `id Guid`, `startDate DateTime`, `endDate DateTime`, `isFullDay bool`, `startTime TimeSpan?`, `endTime TimeSpan?`, `reason string?` |
| [UpdateCategoryCommand](../Rezervise.Application/Features/BusinessCategories/Commands/UpdateCategory/UpdateCategoryCommand.cs) | `categoryId Guid`, `name string`, `description string?`, `iconUrl string?`, `imageUrl string?`, `displayOrder int`, `isActive bool`, `correspondingBusinessType EnumBusinessType?`, `parentCategoryId Guid?` |
| [UpdateEmployeeAccountRequest](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs) | `email string?`, `password string?` |
| [UpdateEmployeeCommand](../Rezervise.Application/Features/Employees/Commands/UpdateEmployee/UpdateEmployeeCommand.cs) | `employeeId Guid`, `businessId Guid`, `ownerId Guid`, `firstName string`, `lastName string`, `title string?`, `bio string?`, `profilePictureUrl string?`, `phoneNumber string`, `email string?`, `displayOrder int` |
| [UpdateEmployeeServicesRequest](../Rezervise.Api.Mobil/Controllers/EmployeesController.cs) | `serviceIds List<Guid>` |
| [UpdateReviewCommand](../Rezervise.Application/Features/Reviews/Commands/UpdateReview/UpdateReviewCommand.cs) | `reviewId Guid`, `userId Guid`, `rating int`, `comment string` |
| [UpdateServiceCommand](../Rezervise.Application/Features/Services/Commands/UpdateService/UpdateServiceCommand.cs) | `serviceId Guid`, `businessId Guid`, `ownerId Guid`, `name string`, `description string?`, `price decimal?`, `currency string`, `durationInMinutes int`, `serviceCategoryId Guid` |
| [UpdateUserLanguageCommand](../Rezervise.Application/Features/Users/Commands/UpdateUserLanguage/UpdateUserLanguageCommand.cs) | `userId Guid`, `languageCode string` |
| [UpdateUserProfileCommand](../Rezervise.Application/Features/Users/Commands/UpdateUserProfile/UpdateUserProfileCommand.cs) | `userId Guid`, `firstName string`, `lastName string`, `email string?`, `dateOfBirth DateTime?`, `profilePictureUrl string?`, `cityId int?`, `districtId int?` |
| [UpdateWorkingHourCommand](../Rezervise.Application/Features/WorkingHours/Commands/UpdateWorkingHour/UpdateWorkingHourCommand.cs) | `workingHourId Guid`, `businessId Guid`, `ownerId Guid`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool` |
| [UserDto](../Rezervise.Application/Common/DTOs/UserDto.cs) | `id Guid`, `firstName string`, `lastName string`, `email string`, `phoneNumber string`, `role EnumUserRole`, `dateOfBirth DateTime?`, `profilePictureUrl string?`, `cityId int?`, `districtId int?`, `isEmailVerified bool`, `isPhoneVerified bool`, `createdAt DateTime`, `fullName string` |
| [VerifyEmailCommand](../Rezervise.Application/Features/Users/Commands/VerifyEmail/VerifyEmailCommand.cs) | `userId Guid`, `verificationCode string` |
| [VerifyEmailTokenCommand](../Rezervise.Application/Features/Users/Commands/VerifyEmailToken/VerifyEmailTokenCommand.cs) | `token string` |
| [VerifyPhoneOtpCommand](../Rezervise.Application/Features/Users/Commands/VerifyPhoneOtp/VerifyPhoneOtpCommand.cs) | `phoneNumber string`, `code string` |
| [WorkingHourDto](../Rezervise.Application/Common/DTOs/WorkingHourDto.cs) | `id Guid`, `businessId Guid`, `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool`, `dayName string` |
| [WorkingHourInput](../Rezervise.Application/Common/DTOs/WorkingHourInput.cs) | `dayOfWeek DayOfWeek`, `startTime TimeSpan`, `endTime TimeSpan`, `isClosed bool` |
