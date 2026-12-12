import { request } from '@/utils/request';
import { UpdateLogResponseModel } from '@/api/mslapi/model/updateLog';

export async function getMaioKcUpdateLog() {
  return await request.get<UpdateLogResponseModel>({
    url: '/query/changelogs?software=MaioKc',
    baseURL: 'https://api.mslmc.cn/v3',
  });
}
