START TRANSACTION;

CREATE TABLE `MatchHistoryOutboxMessages` (
    `Id` varchar(36) CHARACTER SET utf8mb4 NOT NULL,
    `MatchId` bigint NOT NULL,
    `PlayerProfileId` bigint NOT NULL,
    `PayloadJson` longtext CHARACTER SET utf8mb4 NOT NULL,
    `CreatedAtUtc` datetime(6) NOT NULL,
    `NextAttemptAtUtc` datetime(6) NOT NULL,
    `Attempts` int NOT NULL,
    `PublishedAtUtc` datetime(6) NULL,
    `LeaseId` varchar(36) CHARACTER SET utf8mb4 NULL,
    `LeaseUntilUtc` datetime(6) NULL,
    `LastFailureType` varchar(128) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_MatchHistoryOutboxMessages` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_MatchHistoryOutboxMessages_Matches_MatchId` FOREIGN KEY (`MatchId`) REFERENCES `Matches` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_MatchHistoryOutboxMessages_Players_PlayerProfileId` FOREIGN KEY (`PlayerProfileId`) REFERENCES `Players` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_MatchHistoryOutboxMessages_MatchId_PlayerProfileId` ON `MatchHistoryOutboxMessages` (`MatchId`, `PlayerProfileId`);

CREATE INDEX `IX_MatchHistoryOutboxMessages_PlayerProfileId` ON `MatchHistoryOutboxMessages` (`PlayerProfileId`);

CREATE INDEX `IX_MatchHistoryOutboxMessages_PublishedAtUtc_NextAttemptAtUtc_L~` ON `MatchHistoryOutboxMessages` (`PublishedAtUtc`, `NextAttemptAtUtc`, `LeaseUntilUtc`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261212143729_MatchHistoryBrokerOutbox', '8.0.8');

COMMIT;
