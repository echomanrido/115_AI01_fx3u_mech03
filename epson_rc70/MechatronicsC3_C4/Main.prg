' =============================================================================
' Epson RC+ 7.0 SPEL+ Program: Mechatronics C3 - C4 Robot Auto Feeder
' Run Window (F5) Functions:
'   main  : Start C# TCP/IP Server on Port #201 (127.0.0.1:2001)
'   main1 : Standalone Auto Test (Feed all 4 workpieces)
'   main2 : Feed YELLOW_LEFT  (P1 -> P10)
'   main3 : Feed YELLOW_RIGHT (P2 -> P12)
'   main4 : Feed SILVER_LEFT  (P3 -> P10)
'   main5 : Feed SILVER_RIGHT (P4 -> P12)
'   main6 : Move C4 to Home Standby (P0)
' =============================================================================

Global Integer g_WorkpieceType
Global Integer g_RobotState
Global String  g_LastFedName$

' -----------------------------------------------------------------------------
' main: C# TCP/IP Remote Feeder Server (Port #201 -> 127.0.0.1:2001)
' -----------------------------------------------------------------------------
Function main
	String cmd$
	Integer i

	Call InitRobot
	Print "============================================"
	Print "Starting C# TCP/IP Server (127.0.0.1:2001)"
	Print "Waiting for C# Fx3uMonitor client..."
	Print "============================================"

	SetNet #201, "127.0.0.1", 2001, CRLF, NONE, 0
	OpenNet #201 As Server
	WaitNet #201
	Print "[OK] C# Client Connected!"

	Do
		If ChkNet(201) > 0 Then
			Line Input #201, cmd$
			cmd$ = Trim$(UCase$(cmd$))
			If Len(cmd$) > 0 Then
				Print "RX CMD from C#: ", cmd$

				Select cmd$
					Case "YELLOW_LEFT"
						Call PickAndPlace(2)
						Print #201, "DONE:YELLOW_LEFT"
					Case "YELLOW_RIGHT"
						Call PickAndPlace(1)
						Print #201, "DONE:YELLOW_RIGHT"
					Case "SILVER_LEFT"
						Call PickAndPlace(4)
						Print #201, "DONE:SILVER_LEFT"
					Case "SILVER_RIGHT"
						Call PickAndPlace(3)
						Print #201, "DONE:SILVER_RIGHT"
					Case "ALL"
						For i = 1 To 4
							Call PickAndPlace(i)
							Print #201, "DONE:" + g_LastFedName$
							Wait 1.0
						Next
						Print #201, "DONE:ALL"
					Case "HOME"
						Go P0
						g_RobotState = 0
						Print #201, "DONE:HOME"
					Case "STATUS"
						Print #201, "STATE:" + Str$(g_RobotState) + ":" + g_LastFedName$
					Case "QUIT"
						Print #201, "BYE"
						Exit Do
					Default
						Print #201, "ERR:UNKNOWN_CMD"
				Send
			EndIf
		ElseIf ChkNet(201) = -3 Then
			Print "C# Client disconnected. Waiting for reconnect..."
			CloseNet #201
			OpenNet #201 As Server
			WaitNet #201
			Print "[OK] C# Client Reconnected!"
		EndIf
		Wait 0.05
	Loop

	CloseNet #201
Fend

' -----------------------------------------------------------------------------
' main1: Standalone Auto Test (4 Workpieces)
' -----------------------------------------------------------------------------
Function main1
	Integer i
	Call InitRobot
	For i = 1 To 4
		Call PickAndPlace(i)
		Wait 1.2
	Next
	Go P0
	g_RobotState = 0
	Print "[DONE] All 4 workpieces fed to Mechatronics C3!"
Fend

Function main2
	Call InitRobot
	Call PickAndPlace(2)
Fend

Function main3
	Call InitRobot
	Call PickAndPlace(1)
Fend

Function main4
	Call InitRobot
	Call PickAndPlace(4)
Fend

Function main5
	Call InitRobot
	Call PickAndPlace(3)
Fend

Function main6
	Call InitRobot
	Go P0
	g_RobotState = 0
Fend

' -----------------------------------------------------------------------------
' InitRobot & PickAndPlace
' -----------------------------------------------------------------------------
Function InitRobot
	Motor On
	Power High
	Speed 60
	Accel 60, 60
	SpeedS 500
	AccelS 2000, 2000
	Tool 0
	MemOff 0
	MemOff 1
	g_RobotState = 0

	' C4 Points: P0=Home, P1~P4=SupplyTray (YL/YR/SL/SR), P10/P11=Left, P12/P13=Right
	P0  = XY(200, 260, 340,  90, 0, 180)
	P1  = XY(320, 210, 140,  90, 0, 180)
	P2  = XY(320, 150, 140,  90, 0, 180)
	P3  = XY(320,  90, 140,  90, 0, 180)
	P4  = XY(320,  30, 140,  90, 0, 180)
	P10 = XY(  0, 355, 220,  90, 0, 180)
	P11 = XY(  0, 355, 310,  90, 0, 180)
	P12 = XY(  0, 355, 220, -90, 0, 180)
	P13 = XY(  0, 355, 310, -90, 0, 180)

	Call ResetSimWorkpieces
Fend

Function ResetSimWorkpieces
	SimSet WP1_YL_Body.Visible, True
	SimSet WP1_YL_Notch.Visible, True
	SimSet WP1_YL_Hole.Visible, True
	SimSet WP2_YR_Body.Visible, True
	SimSet WP2_YR_Notch.Visible, True
	SimSet WP2_YR_Hole.Visible, True
	SimSet WP3_SL_Body.Visible, True
	SimSet WP3_SL_Notch.Visible, True
	SimSet WP3_SL_Hole.Visible, True
	SimSet WP4_SR_Body.Visible, True
	SimSet WP4_SR_Notch.Visible, True
	SimSet WP4_SR_Hole.Visible, True
	Call HideAllMagWorkpieces
Fend

Function HideAllMagWorkpieces
	SimSet Mag_YL_Body.Visible, False
	SimSet Mag_YL_Notch.Visible, False
	SimSet Mag_YL_Hole.Visible, False
	SimSet Mag_YR_Body.Visible, False
	SimSet Mag_YR_Notch.Visible, False
	SimSet Mag_YR_Hole.Visible, False
	SimSet Mag_SL_Body.Visible, False
	SimSet Mag_SL_Notch.Visible, False
	SimSet Mag_SL_Hole.Visible, False
	SimSet Mag_SR_Body.Visible, False
	SimSet Mag_SR_Notch.Visible, False
	SimSet Mag_SR_Hole.Visible, False
Fend

Function SetTrayWorkpieceVisible(workType As Integer, showIt As Boolean)
	Select workType
		Case 1
			SimSet WP1_YL_Body.Visible, showIt
			SimSet WP1_YL_Notch.Visible, showIt
			SimSet WP1_YL_Hole.Visible, showIt
		Case 2
			SimSet WP2_YR_Body.Visible, showIt
			SimSet WP2_YR_Notch.Visible, showIt
			SimSet WP2_YR_Hole.Visible, showIt
		Case 3
			SimSet WP3_SL_Body.Visible, showIt
			SimSet WP3_SL_Notch.Visible, showIt
			SimSet WP3_SL_Hole.Visible, showIt
		Case 4
			SimSet WP4_SR_Body.Visible, showIt
			SimSet WP4_SR_Notch.Visible, showIt
			SimSet WP4_SR_Hole.Visible, showIt
	Send
Fend

Function ShowMagWorkpiece(workType As Integer)
	Call HideAllMagWorkpieces
	Select workType
		Case 1
			SimSet Mag_YL_Body.Visible, True
			SimSet Mag_YL_Notch.Visible, True
			SimSet Mag_YL_Hole.Visible, True
		Case 2
			SimSet Mag_YR_Body.Visible, True
			SimSet Mag_YR_Notch.Visible, True
			SimSet Mag_YR_Hole.Visible, True
		Case 3
			SimSet Mag_SL_Body.Visible, True
			SimSet Mag_SL_Notch.Visible, True
			SimSet Mag_SL_Hole.Visible, True
		Case 4
			SimSet Mag_SR_Body.Visible, True
			SimSet Mag_SR_Notch.Visible, True
			SimSet Mag_SR_Hole.Visible, True
	Send
Fend

Function PickAndPlace(workType As Integer)
	Integer placeIdx
	Integer safeIdx

	g_WorkpieceType = workType
	g_RobotState = 1

	Select workType
		Case 1
			g_LastFedName$ = "YELLOW_RIGHT"
			placeIdx = 10
			safeIdx = 11
		Case 2
			g_LastFedName$ = "YELLOW_LEFT"
			placeIdx = 12
			safeIdx = 13
		Case 3
			g_LastFedName$ = "SILVER_RIGHT"
			placeIdx = 10
			safeIdx = 11
		Case 4
			g_LastFedName$ = "SILVER_LEFT"
			placeIdx = 12
			safeIdx = 13
		Default
			g_LastFedName$ = "YELLOW_LEFT"
			workType = 1
			placeIdx = 10
			safeIdx = 11
	Send

	Print "C4 Picking: ", g_LastFedName$

	Go P0
	Go P(workType) -TLZ(80) LJM
	Move P(workType)
	MemOn 0
	Call SetTrayWorkpieceVisible(workType, False)
	Wait 0.35

	g_RobotState = 2
	Move P(workType) -TLZ(80)
	Go P(safeIdx) LJM
	Move P(placeIdx)
	MemOff 0
	Call ShowMagWorkpiece(workType)
	Wait 0.35

	Move P(safeIdx)
	MemOn 1
	Wait 0.3
	MemOff 1
	Go P0
	Call SetTrayWorkpieceVisible(workType, True)

	g_RobotState = 3
	Print "C4 Placed to Mech03 Magazine: ", g_LastFedName$
Fend
