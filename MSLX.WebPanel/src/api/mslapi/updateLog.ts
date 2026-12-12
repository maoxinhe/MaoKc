import { request } from '@/utils/request';
import { UpdateLogResponseModel } from '@/api/mslapi/model/updateLog';

export async function getMKCUpdateLog() {
  return await request.get<UpdateLogResponseModel>({
    url: '/query/changelogs?software=MKC',
    baseURL: 'https://api.mslmc.cn/v3',
  });
}
