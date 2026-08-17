import cv2
import json
import base64
import websocket
import requests
import time
import sys
import math

WS_URL = "ws://localhost:8088/ws"
FACE_API_URL = "http://localhost:5023/api/v1/face_predict"

def main():
    # Attempt to open the webcam
    cap = cv2.VideoCapture(0)
    if not cap.isOpened():
        print(json.dumps({"error": "Cannot open webcam device (0)"}))
        sys.stdout.flush()
        return

    ws = None
    try:
        # Connect to blink detection WebSocket server
        try:
            ws = websocket.create_connection(WS_URL, timeout=3.0)
        except Exception as e:
            print(json.dumps({"error": f"Failed to connect to blink detection server: {e}"}))
            sys.stdout.flush()
            cap.release()
            return

        state = "liveness" # liveness -> countdown -> recognize -> success
        total_blinks = 0
        countdown_start = 0
        success_frame = None
        recognized_name = ""
        recognized_confidence = 0.0

        while cap.isOpened():
            ret, frame = cap.read()
            if not ret:
                print(json.dumps({"error": "Failed to read camera frame"}))
                sys.stdout.flush()
                break

            # Encode frame to JPEG
            _, buffer = cv2.imencode('.jpg', frame)
            b64_data = base64.b64encode(buffer).decode('utf-8')
            base64_image = f"data:image/jpeg;base64,{b64_data}"

            if state == "liveness":
                found = False
                try:
                    # Send frame to blink server
                    payload = json.dumps({"image": base64_image})
                    ws.send(payload)
                    
                    # Receive result
                    response = ws.recv()
                    result = json.loads(response)
                    
                    found = result.get("found", False)
                    # We only care about total_blinks if found is True (or update it directly)
                    total_blinks = result.get("total_blinks", total_blinks)

                    # Output status to dotnet app
                    print(json.dumps({
                        "state": "liveness",
                        "found": found,
                        "total_blinks": total_blinks,
                        "frame": base64_image
                    }))
                    sys.stdout.flush()

                    # Check if blinks reached 3
                    if found and total_blinks >= 3:
                        state = "countdown"
                        countdown_start = time.time()

                except Exception as ex:
                    print(json.dumps({
                        "error": f"Blink detection server error: {ex}"
                    }))
                    sys.stdout.flush()
                    # Sleep briefly to avoid spamming errors
                    time.sleep(0.5)

            elif state == "countdown":
                elapsed = time.time() - countdown_start
                remaining = 3.0 - elapsed
                
                if remaining <= 0:
                    state = "recognize"
                    # Capture the current frame for face recognition
                    success_frame = b64_data
                    success_frame_url = base64_image
                else:
                    # Still in countdown, print status with frame and remaining time
                    print(json.dumps({
                        "state": "countdown",
                        "found": True,
                        "total_blinks": 3,
                        "countdown": int(math.ceil(remaining)),
                        "frame": base64_image
                    }))
                    sys.stdout.flush()
                    
                # Small delay to regulate frame rate in countdown
                time.sleep(0.05)

            elif state == "recognize":
                # Print status indicating face recognition is active
                print(json.dumps({
                    "state": "recognize",
                    "found": True,
                    "total_blinks": 3,
                    "countdown": 0,
                    "frame": success_frame_url
                }))
                sys.stdout.flush()

                try:
                    # Send API call to face prediction server
                    # The server expects raw base64 string
                    payload = {
                        "image_base64": success_frame,
                        "threshold": 0.8
                    }
                    response = requests.post(FACE_API_URL, json=payload, timeout=5.0)
                    if response.status_code == 200:
                        res_json = response.json()
                        name_face = res_json.get("name_face", "Unknown")
                        confidence = res_json.get("confidence_score", 0.0)

                        if name_face != "Unknown":
                            # Authorized!
                            print(json.dumps({
                                "state": "success",
                                "found": True,
                                "total_blinks": 3,
                                "name_face": name_face,
                                "confidence_score": confidence,
                                "frame": success_frame_url
                            }))
                            sys.stdout.flush()
                            break # Exit on success
                        else:
                            # Not recognized as a registered user
                            print(json.dumps({
                                "state": "failed",
                                "found": True,
                                "total_blinks": 3,
                                "name_face": "Unknown",
                                "confidence_score": confidence,
                                "frame": success_frame_url
                            }))
                            sys.stdout.flush()
                            # Wait for 2 seconds and restart liveness process
                            time.sleep(2.0)
                            state = "liveness"
                            total_blinks = 0
                    else:
                        print(json.dumps({
                            "error": f"Face recognition API returned status {response.status_code}"
                        }))
                        sys.stdout.flush()
                        time.sleep(2.0)
                        state = "liveness"
                        total_blinks = 0

                except Exception as ex:
                    print(json.dumps({
                        "error": f"Face recognition connection error: {ex}"
                    }))
                    sys.stdout.flush()
                    time.sleep(2.0)
                    state = "liveness"
                    total_blinks = 0

    finally:
        if cap.isOpened():
            cap.release()
        if ws:
            try:
                ws.close()
            except:
                pass

if __name__ == "__main__":
    main()
