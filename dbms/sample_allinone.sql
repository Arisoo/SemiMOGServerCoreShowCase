-- --------------------------------------------------------
-- 호스트:                          127.0.0.1
-- 서버 버전:                        8.0.46 - MySQL Community Server - GPL
-- 서버 OS:                        Win64
-- HeidiSQL 버전:                  12.22.0.7382
-- --------------------------------------------------------

/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET NAMES utf8 */;
/*!50503 SET NAMES utf8mb4 */;
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;


-- wg_config 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_config` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_config`;

-- 테이블 wg_config.account_props_dblist 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_props_dblist` (
  `shardid` bigint NOT NULL,
  `name` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  `primedbconnectionstring` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  `logdbconnectionstring` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  PRIMARY KEY (`shardid`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_config.account_props_dblist:~4 rows (대략적) 내보내기
INSERT INTO `account_props_dblist` (`shardid`, `name`, `primedbconnectionstring`, `logdbconnectionstring`) VALUES
	(1, 'wg_game01', 'server=127.0.0.1; port=3306; database=wg_game01; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;', 'server=127.0.0.1; port=3306; database=wg_log01; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;'),
	(2, 'wg_game02', 'server=127.0.0.1; port=3306; database=wg_game02; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;', 'server=127.0.0.1; port=3306; database=wg_log02; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;'),
	(3, 'wg_game03', 'server=127.0.0.1; port=3306; database=wg_game03; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;', 'server=127.0.0.1; port=3306; database=wg_log03; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;'),
	(4, 'wg_game04', 'server=127.0.0.1; port=3306; database=wg_game04; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;', 'server=127.0.0.1; port=3306; database=wg_log04; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;');

-- 테이블 wg_config.issuewaitingredis_dblist 구조 내보내기
CREATE TABLE IF NOT EXISTS `issuewaitingredis_dblist` (
  `shardid` bigint NOT NULL,
  `name` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  `connectionstring` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  PRIMARY KEY (`shardid`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_config.issuewaitingredis_dblist:~2 rows (대략적) 내보내기
INSERT INTO `issuewaitingredis_dblist` (`shardid`, `name`, `connectionstring`) VALUES
	(1, 'iwr1', '127.0.0.1:6379,defaultDatabase=10,connectTimeout=5000,syncTimeout=5000,asyncTimeout=5000,keepAlive=60'),
	(2, 'iwr2', '127.0.0.1:6379,defaultDatabase=11,connectTimeout=5000,syncTimeout=5000,asyncTimeout=5000,keepAlive=60');

-- 테이블 wg_config.logintokenredis_dblist 구조 내보내기
CREATE TABLE IF NOT EXISTS `logintokenredis_dblist` (
  `shardid` bigint NOT NULL,
  `name` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  `connectionstring` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  PRIMARY KEY (`shardid`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_config.logintokenredis_dblist:~0 rows (대략적) 내보내기
INSERT INTO `logintokenredis_dblist` (`shardid`, `name`, `connectionstring`) VALUES
	(1, 'r1', '127.0.0.1:6379,defaultDatabase=0,connectTimeout=5000,syncTimeout=5000,asyncTimeout=5000,keepAlive=60'),
	(2, 'r2', '127.0.0.1:6379,defaultDatabase=1,connectTimeout=5000,syncTimeout=5000,asyncTimeout=5000,keepAlive=60');

-- 테이블 wg_config.main_dblist 구조 내보내기
CREATE TABLE IF NOT EXISTS `main_dblist` (
  `shardid` bigint NOT NULL,
  `name` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  `accidx_start` bigint NOT NULL,
  `accidx_end` bigint NOT NULL,
  `primedbconnectionstring` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  `logdbconnectionstring` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL,
  PRIMARY KEY (`shardid`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_config.main_dblist:~2 rows (대략적) 내보내기
INSERT INTO `main_dblist` (`shardid`, `name`, `accidx_start`, `accidx_end`, `primedbconnectionstring`, `logdbconnectionstring`) VALUES
	(1, 'wg_main01', 1, 10000000000000, 'server=127.0.0.1; port=3306; database=wg_main01; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;', 'server=127.0.0.1; port=3306; database=wg_commonlog; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;'),
	(2, 'wg_main02', 10000000000012, 90000000000000, 'server=127.0.0.1; port=3306; database=wg_main02; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;', 'server=127.0.0.1; port=3306; database=wg_commonlog; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;');


-- wg_game01 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_game01` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_game01`;

-- 테이블 wg_game01.account_prime_props 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_prime_props` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `recent_dt` datetime NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game01.account_prime_props:~0 rows (대략적) 내보내기

-- 테이블 wg_game01.finances 구조 내보내기
CREATE TABLE IF NOT EXISTS `finances` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `fidx` int NOT NULL,
  `free_quantities` bigint NOT NULL,
  `paid_quantities` bigint NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`,`fidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game01.finances:~0 rows (대략적) 내보내기

-- 테이블 wg_game01.inventoryitems 구조 내보내기
CREATE TABLE IF NOT EXISTS `inventoryitems` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `slotidx` bigint NOT NULL,
  `itemguid` varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  `itemidx` bigint NOT NULL DEFAULT (0),
  `count` bigint NOT NULL DEFAULT (0),
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`,`slotidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game01.inventoryitems:~0 rows (대략적) 내보내기


-- wg_game02 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_game02` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_game02`;

-- 테이블 wg_game02.account_prime_props 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_prime_props` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `recent_dt` datetime NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game02.account_prime_props:~0 rows (대략적) 내보내기

-- 테이블 wg_game02.finances 구조 내보내기
CREATE TABLE IF NOT EXISTS `finances` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `fidx` int NOT NULL,
  `free_quantities` bigint NOT NULL,
  `paid_quantities` bigint NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`,`fidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game02.finances:~0 rows (대략적) 내보내기

-- 테이블 wg_game02.inventoryitems 구조 내보내기
CREATE TABLE IF NOT EXISTS `inventoryitems` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `slotidx` bigint NOT NULL,
  `itemguid` varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  `itemidx` bigint NOT NULL DEFAULT '0',
  `count` bigint NOT NULL DEFAULT '0',
  PRIMARY KEY (`ridx`) USING BTREE,
  UNIQUE KEY `인덱스 2` (`accidx`,`slotidx`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game02.inventoryitems:~0 rows (대략적) 내보내기


-- wg_game03 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_game03` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_game03`;

-- 테이블 wg_game03.account_prime_props 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_prime_props` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `recent_dt` datetime NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game03.account_prime_props:~0 rows (대략적) 내보내기

-- 테이블 wg_game03.finances 구조 내보내기
CREATE TABLE IF NOT EXISTS `finances` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `fidx` int NOT NULL,
  `free_quantities` bigint NOT NULL,
  `paid_quantities` bigint NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`,`fidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game03.finances:~0 rows (대략적) 내보내기

-- 테이블 wg_game03.inventoryitems 구조 내보내기
CREATE TABLE IF NOT EXISTS `inventoryitems` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `slotidx` bigint NOT NULL,
  `itemguid` varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  `itemidx` bigint NOT NULL DEFAULT '0',
  `count` bigint NOT NULL DEFAULT '0',
  PRIMARY KEY (`ridx`) USING BTREE,
  UNIQUE KEY `인덱스 2` (`accidx`,`slotidx`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game03.inventoryitems:~0 rows (대략적) 내보내기


-- wg_game04 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_game04` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_game04`;

-- 테이블 wg_game04.account_prime_props 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_prime_props` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `recent_dt` datetime NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game04.account_prime_props:~0 rows (대략적) 내보내기

-- 테이블 wg_game04.finances 구조 내보내기
CREATE TABLE IF NOT EXISTS `finances` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `fidx` int NOT NULL,
  `free_quantities` bigint NOT NULL,
  `paid_quantities` bigint NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`,`fidx`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game04.finances:~0 rows (대략적) 내보내기

-- 테이블 wg_game04.inventoryitems 구조 내보내기
CREATE TABLE IF NOT EXISTS `inventoryitems` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `slotidx` bigint NOT NULL,
  `itemguid` varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  `itemidx` bigint NOT NULL DEFAULT '0',
  `count` bigint NOT NULL DEFAULT '0',
  PRIMARY KEY (`ridx`) USING BTREE,
  UNIQUE KEY `인덱스 2` (`accidx`,`slotidx`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_game04.inventoryitems:~0 rows (대략적) 내보내기


-- wg_log01 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_log01` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_log01`;

-- 테이블 wg_log01.useraction_common_logs 구조 내보내기
CREATE TABLE IF NOT EXISTS `useraction_common_logs` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `act_dt` datetime NOT NULL,
  `act_guid` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `act_code` int NOT NULL,
  `act_owner` bigint NOT NULL,
  `act_code_name` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `reasoninfo` varchar(1000) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_type` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_idx` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_pre_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL COMMENT '문자열로 표현하는 방치형들을 위해',
  `result_post_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_chg_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_name` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL DEFAULT '',
  `level` bigint NOT NULL DEFAULT '0',
  `iploc` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  PRIMARY KEY (`ridx`,`act_dt`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=ascii COLLATE=ascii_bin;

-- 테이블 데이터 wg_log01.useraction_common_logs:~45 rows (대략적) 내보내기


-- wg_log02 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_log02` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_log02`;

-- 테이블 wg_log02.useraction_common_logs 구조 내보내기
CREATE TABLE IF NOT EXISTS `useraction_common_logs` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `act_dt` datetime NOT NULL,
  `act_guid` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `act_code` int NOT NULL,
  `act_owner` bigint NOT NULL,
  `act_code_name` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `reasoninfo` varchar(1000) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_type` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_idx` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_pre_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL COMMENT '문자열로 표현하는 방치형들을 위해',
  `result_post_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_chg_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_name` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL DEFAULT '',
  `level` bigint NOT NULL DEFAULT '0',
  `iploc` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  PRIMARY KEY (`ridx`,`act_dt`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=ascii COLLATE=ascii_bin;

-- 테이블 데이터 wg_log02.useraction_common_logs:~6 rows (대략적) 내보내기


-- wg_log03 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_log03` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_log03`;

-- 테이블 wg_log03.useraction_common_logs 구조 내보내기
CREATE TABLE IF NOT EXISTS `useraction_common_logs` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `act_dt` datetime NOT NULL,
  `act_guid` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `act_code` int NOT NULL,
  `act_owner` bigint NOT NULL,
  `act_code_name` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `reasoninfo` varchar(1000) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_type` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_idx` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_pre_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL COMMENT '문자열로 표현하는 방치형들을 위해',
  `result_post_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_chg_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_name` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL DEFAULT '',
  `level` bigint NOT NULL DEFAULT '0',
  `iploc` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  PRIMARY KEY (`ridx`,`act_dt`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=ascii COLLATE=ascii_bin;

-- 테이블 데이터 wg_log03.useraction_common_logs:~12 rows (대략적) 내보내기


-- wg_log04 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_log04` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_log04`;

-- 테이블 wg_log04.useraction_common_logs 구조 내보내기
CREATE TABLE IF NOT EXISTS `useraction_common_logs` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `act_dt` datetime NOT NULL,
  `act_guid` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `act_code` int NOT NULL,
  `act_owner` bigint NOT NULL,
  `act_code_name` varchar(200) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `reasoninfo` varchar(1000) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_type` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_idx` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_pre_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL COMMENT '문자열로 표현하는 방치형들을 위해',
  `result_post_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_chg_count` text CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `result_name` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_bin NOT NULL DEFAULT '',
  `level` bigint NOT NULL DEFAULT '0',
  `iploc` varchar(500) CHARACTER SET ascii COLLATE ascii_bin NOT NULL DEFAULT '',
  PRIMARY KEY (`ridx`,`act_dt`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=ascii COLLATE=ascii_bin;

-- 테이블 데이터 wg_log04.useraction_common_logs:~0 rows (대략적) 내보내기


-- wg_main01 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_main01` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_main01`;

-- 테이블 wg_main01.account_props_shardlink 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_props_shardlink` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `shardid` bigint NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`)
) ENGINE=InnoDB AUTO_INCREMENT=7 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_main01.account_props_shardlink:~4 rows (대략적) 내보내기
INSERT INTO `account_props_shardlink` (`ridx`, `accidx`, `shardid`) VALUES
	(1, 1, 2),
	(2, 2, 3),
	(3, 3, 4),
	(4, 4, 1),
	(5, 5, 2),
	(6, 6, 3);

-- 테이블 wg_main01.accountcredentiallink 구조 내보내기
CREATE TABLE IF NOT EXISTS `accountcredentiallink` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accountidx` bigint NOT NULL,
  `token` varchar(512) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `tokensum` bigint NOT NULL,
  `pwd` varchar(512) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `ctype` varchar(50) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `create_dt` datetime NOT NULL,
  `recent_dt` datetime NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 3` (`token`),
  KEY `인덱스 2` (`accountidx`)
) ENGINE=InnoDB AUTO_INCREMENT=7 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_main01.accountcredentiallink:~4 rows (대략적) 내보내기
INSERT INTO `accountcredentiallink` (`ridx`, `accountidx`, `token`, `tokensum`, `pwd`, `ctype`, `create_dt`, `recent_dt`) VALUES
	(1, 1, '2', 50, 'string', 'string', '2026-11-09 18:06:31', '2026-11-09 18:06:31'),
	(2, 2, '4', 52, 'string', 'string', '2026-11-09 18:06:37', '2026-11-09 18:06:37'),
	(3, 3, '6', 54, 'string', 'string', '2026-11-09 18:06:42', '2026-11-09 18:06:42'),
	(4, 4, 'string261124001', 1112, 'string', 'string', '2026-11-24 15:28:15', '2026-11-24 15:28:15'),
	(5, 5, 'test', 448, 'test', 'idpwd', '2026-12-23 17:16:33', '2026-12-23 17:16:33'),
	(6, 6, 'dummyright', 1098, 'test', 'idpwd', '2026-12-29 14:40:47', '2026-12-29 14:55:53');

-- 테이블 wg_main01.accountmember 구조 내보내기
CREATE TABLE IF NOT EXISTS `accountmember` (
  `accidx` bigint NOT NULL AUTO_INCREMENT,
  `create_dt` datetime NOT NULL,
  `recent_dt` datetime NOT NULL,
  `last_login_dt` datetime NOT NULL,
  PRIMARY KEY (`accidx`)
) ENGINE=InnoDB AUTO_INCREMENT=7 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_main01.accountmember:~3 rows (대략적) 내보내기
INSERT INTO `accountmember` (`accidx`, `create_dt`, `recent_dt`, `last_login_dt`) VALUES
	(1, '2026-11-09 18:06:31', '2026-11-09 18:06:31', '2026-11-09 18:06:31'),
	(2, '2026-11-09 18:06:37', '2026-11-09 18:06:37', '2026-11-09 18:06:37'),
	(3, '2026-11-09 18:06:42', '2026-11-09 18:06:42', '2026-11-09 18:06:42'),
	(4, '2026-11-24 15:28:15', '2026-11-24 15:28:15', '2026-11-24 15:28:15'),
	(5, '2026-12-23 17:16:33', '2026-12-23 17:16:33', '2026-12-23 17:16:33'),
	(6, '2026-12-29 14:40:47', '2026-12-29 14:40:47', '2026-12-29 14:55:53');

-- 프로시저 wg_main01.sp_accountlogin 구조 내보내기
DELIMITER //
CREATE PROCEDURE `sp_accountlogin`(
	IN `_cd_type` VARCHAR(10),
	IN `_nation` VARCHAR(50),
	IN `_acctoken` VARCHAR(512),
	IN `_pwdtoken` varchar(512),
	IN `_tokensum` BIGINT
)
begin

declare nb 		int;
declare accidxrt 		bigint;

set nb 		= 0;
set accidxrt 	= 0;

select accountidx into accidxrt from accountcredentiallink where token = _acctoken;

if accidxrt = 0 then
	insert accountmember(create_dt,recent_dt,last_login_dt) values (now(), NOW(), now());
	
	set accidxrt = LAST_INSERT_ID();
	
	insert accountcredentiallink(accountidx,token,tokensum,pwd,ctype,create_dt,recent_dt ) values (accidxrt , _acctoken, _tokensum, _pwdtoken, _cd_type, now() , now());
	
	set nb = 1;	
else

	update accountcredentiallink set recent_dt = now() where accountidx = accidxrt; 
	update accountmember set last_login_dt = now() where accidx = accidxrt;
 
end if;
 
 select *, nb as Newjoin , now() as cur_dt from accountmember where accidx = accidxrt;
 
end//
DELIMITER ;


-- wg_main02 데이터베이스 구조 내보내기
CREATE DATABASE IF NOT EXISTS `wg_main02` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_bin */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `wg_main02`;

-- 테이블 wg_main02.account_props_shardlink 구조 내보내기
CREATE TABLE IF NOT EXISTS `account_props_shardlink` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accidx` bigint NOT NULL,
  `shardid` bigint NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 2` (`accidx`)
) ENGINE=InnoDB AUTO_INCREMENT=8 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_main02.account_props_shardlink:~7 rows (대략적) 내보내기
INSERT INTO `account_props_shardlink` (`ridx`, `accidx`, `shardid`) VALUES
	(1, 10000000000012, 1),
	(2, 10000000000013, 2),
	(3, 10000000000014, 3),
	(4, 10000000000015, 4),
	(5, 10000000000016, 1),
	(6, 10000000000017, 2),
	(7, 10000000000018, 3);

-- 테이블 wg_main02.accountcredentiallink 구조 내보내기
CREATE TABLE IF NOT EXISTS `accountcredentiallink` (
  `ridx` bigint NOT NULL AUTO_INCREMENT,
  `accountidx` bigint NOT NULL,
  `token` varchar(512) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `tokensum` bigint NOT NULL,
  `pwd` varchar(512) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `ctype` varchar(50) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  `create_dt` datetime NOT NULL,
  `recent_dt` datetime NOT NULL,
  PRIMARY KEY (`ridx`),
  UNIQUE KEY `인덱스 3` (`token`),
  KEY `인덱스 2` (`accountidx`)
) ENGINE=InnoDB AUTO_INCREMENT=8 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_main02.accountcredentiallink:~7 rows (대략적) 내보내기
INSERT INTO `accountcredentiallink` (`ridx`, `accountidx`, `token`, `tokensum`, `pwd`, `ctype`, `create_dt`, `recent_dt`) VALUES
	(1, 10000000000012, '1', 49, 'string', 'string', '2026-11-09 18:06:27', '2026-11-09 18:06:27'),
	(2, 10000000000013, '3', 51, 'string', 'string', '2026-11-09 18:06:34', '2026-11-09 18:06:34'),
	(3, 10000000000014, '5', 53, 'string', 'string', '2026-11-09 18:06:39', '2026-11-09 18:06:39'),
	(4, 10000000000015, 'string', 663, 'string', 'string', '2026-11-09 18:14:56', '2026-11-27 11:13:54'),
	(5, 10000000000016, 'dumtest1', 823, 'test', 'idpwd', '2026-12-23 17:25:09', '2026-12-29 14:30:28'),
	(6, 10000000000017, 'dummytest01', 1101, 'test', 'idpwd', '2026-12-29 14:40:53', '2026-12-29 14:46:35'),
	(7, 10000000000018, 'dummyleft', 983, 'test', 'idpwd', '2026-12-29 14:55:50', '2026-12-29 14:55:50');

-- 테이블 wg_main02.accountmember 구조 내보내기
CREATE TABLE IF NOT EXISTS `accountmember` (
  `accidx` bigint NOT NULL AUTO_INCREMENT,
  `create_dt` datetime NOT NULL,
  `recent_dt` datetime NOT NULL,
  `last_login_dt` datetime NOT NULL,
  PRIMARY KEY (`accidx`)
) ENGINE=InnoDB AUTO_INCREMENT=10000000000019 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin;

-- 테이블 데이터 wg_main02.accountmember:~7 rows (대략적) 내보내기
INSERT INTO `accountmember` (`accidx`, `create_dt`, `recent_dt`, `last_login_dt`) VALUES
	(10000000000012, '2026-11-09 18:06:27', '2026-11-09 18:06:27', '2026-11-09 18:06:27'),
	(10000000000013, '2026-11-09 18:06:34', '2026-11-09 18:06:34', '2026-11-09 18:06:34'),
	(10000000000014, '2026-11-09 18:06:39', '2026-11-09 18:06:39', '2026-11-09 18:06:39'),
	(10000000000015, '2026-11-09 18:14:56', '2026-11-09 18:14:56', '2026-11-27 11:13:54'),
	(10000000000016, '2026-12-23 17:25:09', '2026-12-23 17:25:09', '2026-12-29 14:30:28'),
	(10000000000017, '2026-12-29 14:40:53', '2026-12-29 14:40:53', '2026-12-29 14:46:35'),
	(10000000000018, '2026-12-29 14:55:50', '2026-12-29 14:55:50', '2026-12-29 14:55:50');

-- 프로시저 wg_main02.sp_accountlogin 구조 내보내기
DELIMITER //
CREATE PROCEDURE `sp_accountlogin`(
	IN `_cd_type` VARCHAR(10),
	IN `_nation` VARCHAR(50),
	IN `_acctoken` VARCHAR(512),
	IN `_pwdtoken` varchar(512),
	IN `_tokensum` BIGINT
)
begin

declare nb 		int;
declare accidxrt 		bigint;

set nb 		= 0;
set accidxrt 	= 0;

select accountidx into accidxrt from accountcredentiallink where token = _acctoken;

if accidxrt = 0 then
	insert accountmember(create_dt,recent_dt,last_login_dt) values (now(), NOW(), now());
	
	set accidxrt = LAST_INSERT_ID();
	
	insert accountcredentiallink(accountidx,token,tokensum,pwd,ctype,create_dt,recent_dt ) values (accidxrt , _acctoken, _tokensum, _pwdtoken, _cd_type, now() , now());
	
	set nb = 1;	
else

	update accountcredentiallink set recent_dt = now() where accountidx = accidxrt; 
	update accountmember set last_login_dt = now() where accidx = accidxrt;
 
end if;
 
 select *, nb as Newjoin , now() as cur_dt from accountmember where accidx = accidxrt;
 
end//
DELIMITER ;

/*!40103 SET TIME_ZONE=IFNULL(@OLD_TIME_ZONE, 'system') */;
/*!40101 SET SQL_MODE=IFNULL(@OLD_SQL_MODE, '') */;
/*!40014 SET FOREIGN_KEY_CHECKS=IFNULL(@OLD_FOREIGN_KEY_CHECKS, 1) */;
/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40111 SET SQL_NOTES=IFNULL(@OLD_SQL_NOTES, 1) */;
