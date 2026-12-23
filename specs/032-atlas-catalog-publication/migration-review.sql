START TRANSACTION;

CREATE TABLE `CatalogAsset` (
    `ImageId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Sha256` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
    `PngBytes` longblob NOT NULL,
    CONSTRAINT `PK_CatalogAsset` PRIMARY KEY (`ImageId`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `CatalogContext` (
    `ContextId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Generation` bigint NOT NULL,
    CONSTRAINT `PK_CatalogContext` PRIMARY KEY (`ContextId`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `CatalogQuestion` (
    `QuestionId` binary(16) NOT NULL,
    `ContextId` char(36) COLLATE ascii_general_ci NOT NULL,
    `SourceJson` longtext CHARACTER SET utf8mb4 NOT NULL,
    `SourceSha256` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
    `Active` tinyint(1) NOT NULL,
    CONSTRAINT `PK_CatalogQuestion` PRIMARY KEY (`QuestionId`),
    CONSTRAINT `FK_CatalogQuestion_Questions_QuestionId` FOREIGN KEY (`QuestionId`) REFERENCES `Questions` (`QuestionId`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `CatalogRelease` (
    `PublicationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ContextId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Environment` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `ManifestJson` longtext CHARACTER SET utf8mb4 NOT NULL,
    `ManifestSha256` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(16) CHARACTER SET utf8mb4 NOT NULL,
    `Generation` bigint NOT NULL,
    `DataReceiptJson` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_CatalogRelease` PRIMARY KEY (`PublicationId`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `CatalogTaxonomyNode` (
    `Kind` varchar(16) CHARACTER SET utf8mb4 NOT NULL,
    `Id` char(36) COLLATE ascii_general_ci NOT NULL,
    `ContextId` char(36) COLLATE ascii_general_ci NOT NULL,
    `ParentId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Number` bigint NOT NULL,
    `IdentityJson` longtext CHARACTER SET utf8mb4 NOT NULL,
    `Description` longtext CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_CatalogTaxonomyNode` PRIMARY KEY (`Kind`, `Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `CatalogChunk` (
    `PublicationId` char(36) COLLATE ascii_general_ci NOT NULL,
    `Index` int NOT NULL,
    `ChunkJson` longtext CHARACTER SET utf8mb4 NOT NULL,
    `ChunkSha256` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_CatalogChunk` PRIMARY KEY (`PublicationId`, `Index`),
    CONSTRAINT `FK_CatalogChunk_CatalogRelease_PublicationId` FOREIGN KEY (`PublicationId`) REFERENCES `CatalogRelease` (`PublicationId`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_CatalogQuestion_ContextId_Active` ON `CatalogQuestion` (`ContextId`, `Active`);

CREATE INDEX `IX_CatalogRelease_ContextId` ON `CatalogRelease` (`ContextId`);

CREATE INDEX `IX_CatalogTaxonomyNode_ContextId` ON `CatalogTaxonomyNode` (`ContextId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261213132830_AtlasCatalogPublication', '8.0.8');

COMMIT;
