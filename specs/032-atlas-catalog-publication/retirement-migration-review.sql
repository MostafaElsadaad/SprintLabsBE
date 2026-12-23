START TRANSACTION;

CREATE TABLE `CatalogRetirement` (
    `QuestionId` binary(16) NOT NULL,
    `ContextId` char(36) COLLATE ascii_general_ci NOT NULL,
    `PublicationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `RetiredAtUtc` datetime(6) NOT NULL,
    CONSTRAINT `PK_CatalogRetirement` PRIMARY KEY (`QuestionId`),
    CONSTRAINT `FK_CatalogRetirement_Questions_QuestionId` FOREIGN KEY (`QuestionId`) REFERENCES `Questions` (`QuestionId`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_CatalogRetirement_ContextId` ON `CatalogRetirement` (`ContextId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261213181558_CatalogLegacyRetirement', '8.0.8');

COMMIT;
