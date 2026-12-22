import numpy as np
import pandas as pd
import onnxruntime as ort
from sklearn.ensemble import RandomForestRegressor
from skl2onnx import convert_sklearn
from skl2onnx.common.data_types import FloatTensorType

# Load CSV exported from Udyog ("Export Training CSV")
df = pd.read_csv("udyog_training_data.csv")

if "DayIndex" not in df.columns:
    df["Date"] = pd.to_datetime(df["Date"])
    df = df.sort_values("Date").reset_index(drop=True)
    df["DayIndex"] = np.arange(1, len(df) + 1, dtype=np.float32)
    df["DayOfWeek"] = df["Date"].dt.dayofweek.astype(np.float32)
    df["Month"] = df["Date"].dt.month.astype(np.float32)
    df["Prev7DayAvg"] = (
        df["TotalSales"].rolling(7, min_periods=1).mean().shift(1)
        .fillna(df["TotalSales"]).astype(np.float32)
    )

X = df[["DayIndex", "DayOfWeek", "Month", "Prev7DayAvg"]].values.astype(np.float32)
y = df["TotalSales"].values.astype(np.float32)

model = RandomForestRegressor(n_estimators=150, max_depth=8, random_state=42)
model.fit(X, y)

initial_type = [("float_input", FloatTensorType([None, 4]))]
onnx_model = convert_sklearn(model, initial_types=initial_type, target_opset=15)

output_file = "udyog_custom_rf.onnx"
with open(output_file, "wb") as f:
    f.write(onnx_model.SerializeToString())

sess = ort.InferenceSession(output_file)
pred = sess.run(None, {"float_input": X[-1:]})[0]
print(f"Saved {output_file}! Sample next-day prediction: INR {float(pred.ravel()[0]):.2f}")
