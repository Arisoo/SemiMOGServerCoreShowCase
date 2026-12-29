# 라이센스 및 개요

MIT 라이센스  
emailto: veruna2k@naver.com  
대규모 동접 처리 커버  
LoL처럼 outgame에서 자산을 관리하고, 매치큐를 돌려 자동매치시켜 룸에서 실시간 멀티플레이  
응답속도를 높이기 위해, SAEA + Struct Serialization을 사용  

# 브랜치 설명

main - release/live  
그외 - release 를 위해 달리는 실제 워킹 브랜치

실무에서 가장 많이 쓰이는 main은 릴리즈, version-featured-branch 단위 사용  

# Frameworks

C# .NET 8  
RESTful Asp.Net Core WebAPI  
SAEA TCPIP  
MemoryPack (struct serialization)  
gRPC (standard + BIDI communication)  
Redis  
MySQL  
Dapper  
Log4Net 

# 기능

https://docs.google.com/presentation/d/11iyznlK8Y7JPYFjZZHqh8CI5jXOHPW-LhupHorCoj-c/edit?usp=sharing (서버구조도)  
Virtual Waiting Room  (대기열)  
RealTime Multiplayer RoomMatch Architecture 

# IDE 및 실행 요약

Visual Studio 2022 17.14.45  
Servers/0-SemiMOGServerCore-ServerAll.sln  
Servers/log4net.config를 각 서버 실행파일 동일폴더에 복사  
Servers/_startbatchfromdebugbuild.bat  
Common - Unity, Server 공통 클래스 라이브러리  

