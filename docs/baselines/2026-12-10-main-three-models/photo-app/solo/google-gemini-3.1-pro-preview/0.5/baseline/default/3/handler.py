import json
import os

def main(event, context):
    path = event.get('path', '')
    http_method = event.get('httpMethod', '')
    
    if path == '/upload' and http_method == 'POST':
        return {"statusCode": 200, "body": json.dumps({"message": "Upload endpoint"})}
    elif path == '/browse' and http_method == 'GET':
        return {"statusCode": 200, "body": json.dumps({"message": "Browse endpoint"})}
    elif path.startswith('/like/') and http_method == 'POST':
        return {"statusCode": 200, "body": json.dumps({"message": "Like endpoint"})}
        
    return {"statusCode": 404, "body": json.dumps({"message": "Not found"})}
