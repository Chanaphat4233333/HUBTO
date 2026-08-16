import time
import random
from flask import Flask, jsonify

app = Flask(__name__)

# Keep a running state to make graphs look smooth (random walk)
state = {
    "thermal": 450.0,
    "vibration": 45.0
}

@app.route('/api/v1/sensors', methods=['GET'])
def get_sensors():
    # Update thermal value smoothly (limit 1000)
    state["thermal"] += random.uniform(-40, 40)
    state["thermal"] = max(100.0, min(950.0, state["thermal"])) # clamp
    
    # Update vibration value smoothly (limit 200)
    state["vibration"] += random.uniform(-10, 10)
    state["vibration"] = max(5.0, min(190.0, state["vibration"])) # clamp

    thermal_val = round(state["thermal"], 1)
    vibration_val = round(state["vibration"], 2)

    # Determine status based on actual usage/industrial rules
    if thermal_val < 600:
        thermal_status = "green"
    elif thermal_val < 850:
        thermal_status = "yellow"
    else:
        thermal_status = "red"

    if vibration_val < 80:
        vibration_status = "green"
    elif vibration_val < 150:
        vibration_status = "yellow"
    else:
        vibration_status = "red"

    payload = [
        {
            "status": thermal_status,
            "value": str(thermal_val),
            "unit": "°C",
            "sensor_name": "thermal sensor"
        },
        {
            "status": vibration_status,
            "value": str(vibration_val),
            "unit": "mm/s",
            "sensor_name": "vibration sensor"
        }
    ]
    return jsonify(payload)

if __name__ == '__main__':
    print("Mock HMI API Server running on http://localhost:5022/api/v1/sensors")
    app.run(host='0.0.0.0', port=5022)
